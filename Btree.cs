using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;

namespace RvB.Trees;

/// <summary>
/// Based on BTree chapter in "Introduction to Algorithms", by Thomas Cormen, Charles Leiserson, Ronald Rivest.
/// 
/// This implementation is not thread-safe, and user must handle thread-safety.
/// </summary>
/// <typeparam name="TKey">Type of BTree Key.</typeparam>
/// <typeparam name="TValue">Type of BTree value associated with each Key.</typeparam>
public sealed class BTree<TKey, TValue> {
    private readonly IComparer<TKey> _comparer;

    private sealed class Entry : IEquatable<Entry> {
        public TKey Key { get; set; }

        public TValue Value { get; set; }

        public Entry(TKey key, TValue value) {
            Key = key;
            Value = value;
        }

        public bool Equals(Entry? other) {
            if (other is null)
                return false;
            if (Key is null) {
                if (other.Key is not null) {
                    return false;
                }
            } else if (!Key.Equals(other.Key))
                return false;
            if (Value is null) {
                if (other.Value is not null) {
                    return false;
                }
            } else if (!Value.Equals(other.Value))
                return false;
            return true;
            //return other is not null && Key.Equals(other.Key) && Value.Equals(other.Value);
        }

        public override bool Equals(object? obj) {
            return Equals(obj as Entry);
        }

        public override int GetHashCode() {
            return HashCode.Combine(Key, Value);
        }
    }

    private sealed class Node {
        public Node(int degree) {
            Children = new List<Node>(degree);
            Entries = new List<Entry>(degree);
        }

        public List<Node> Children { get; set; }

        public List<Entry> Entries { get; set; }

        public bool IsLeaf => Children.Count == 0;
    }

    public BTree(int degree) : this(degree, null) { }

    public BTree(int degree, IComparer<TKey>? comparer) {
        if (degree < 2) {
            throw new ArgumentException("BTree degree must be at least 2", nameof(degree));
        }
        _degree = degree;
        _comparer = comparer ?? Comparer<TKey>.Default;
        _root = new Node(degree);
        Height = 1;
    }

    public int Height { get; private set; }

    private Node _root;
    private readonly int _degree;

    /// <summary>
    /// Searches a key in the BTree, returning the entry with it and with the value.
    /// </summary>
    /// <param name="key">Key being searched.</param>
    /// <returns>Entry for that key, null otherwise.</returns>
    public bool TryFind(TKey key, [MaybeNullWhen(false)] out TValue value) {
        return TrySearchInternal(_root, key, out value);
    }

    /// <summary>
    /// Inserts a new key associated with a value in the BTree. This
    /// operation splits nodes as required to keep the BTree properties.
    /// </summary>
    /// <param name="key">Key to be inserted.</param>
    /// <param name="value">Value to be associated with inserted key.</param>
    public void Insert(TKey key, TValue value) {
        // there is space in the root node
        if (!HasReachedMaxEntries(_root)) {
            InsertNonFull(_root, key, value);
            return;
        }

        // need to create new node and have it split
        Node oldRoot = _root;
        _root = new Node(_degree);
        _root.Children.Add(oldRoot);
        SplitChild(_root, 0, oldRoot);
        InsertNonFull(_root, key, value);

        Height++;
    }

    /// <summary>
    /// Deletes a key from the BTree. This operations moves keys and nodes
    /// as required to keep the BTree properties.
    /// </summary>
    /// <param name="key">Key to be deleted.</param>
    public void Delete(TKey key) {
        DeleteInternal(_root, key);

        // if root's last entry was moved to a child node, remove it
        if (_root.Entries.Count == 0 && !_root.IsLeaf) {
            _root = _root.Children.Single();
            Height--;
        }
    }

    /// <summary>
    /// Internal method to delete keys from the BTree
    /// </summary>
    /// <param name="node">Node to use to start search for the key.</param>
    /// <param name="key">Key to be deleted.</param>
    private void DeleteInternal(Node node, TKey key) {
        int i = node.Entries.TakeWhile(entry => _comparer.Compare(key, entry.Key) > 0).Count();

        // found key in node, so delete if from it
        if (i < node.Entries.Count && _comparer.Compare(node.Entries[i].Key, key) == 0) {
            DeleteKeyFromNode(node, key, i);
            return;
        }

        // delete key from subtree
        if (!node.IsLeaf) {
            DeleteKeyFromSubtree(node, key, i);
        }
    }

    /// <summary>
    /// Helper method that deletes a key from a subtree.
    /// </summary>
    /// <param name="parentNode">Parent node used to start search for the key.</param>
    /// <param name="key">Key to be deleted.</param>
    /// <param name="subtreeIndexInNode">Index of subtree node in the parent node.</param>
    private void DeleteKeyFromSubtree(Node parentNode, TKey key, int subtreeIndexInNode) {
        Node childNode = parentNode.Children[subtreeIndexInNode];

        // node has reached min # of entries, and removing any from it will break the btree property,
        // so this block makes sure that the "child" has at least "degree" # of nodes by moving an 
        // entry from a sibling node or merging nodes
        if (HasReachedMinEntries(childNode)) {
            int leftIndex = subtreeIndexInNode - 1;
            var leftSibling = subtreeIndexInNode > 0 ? parentNode.Children[leftIndex] : null;

            int rightIndex = subtreeIndexInNode + 1;
            var rightSibling = subtreeIndexInNode < parentNode.Children.Count - 1 ? parentNode.Children[rightIndex] : null;

            if (leftSibling != null && leftSibling.Entries.Count > _degree - 1) {
                // left sibling has a node to spare, so this moves one node from left sibling 
                // into parent's node and one node from parent into this current node ("child")

                /*
                 * Entries
                 * child   = [ c1 c2 ]    => [ p2 c1 c2 ]
                 * parent  = [ p1 p2 p3 ] => [ p1 s3 p3 ]
                 * sibling = [ s1 s2 s3 ] => [ s1 s2 ]
                 * 
                 * Children
                 * 
                 * Move(Node1, Index1, Node2, Index2, Node3, Index3)
                 * Left:
                 * childNode, 0, parentNode, subtreeIndexInNode, leftSibling, leftSibling.Entries.Count - 1
                 * Right:
                 * childNode, childNode.Entries.Count, parentNode, subtreeIndexInNode, rightSibling, 0
                 */

                childNode.Entries.Insert(0, parentNode.Entries[subtreeIndexInNode]);
                parentNode.Entries[subtreeIndexInNode] = leftSibling.Entries.Last();
                leftSibling.Entries.RemoveAt(leftSibling.Entries.Count - 1);

                if (!leftSibling.IsLeaf) {
                    childNode.Children.Insert(0, leftSibling.Children.Last());
                    leftSibling.Children.RemoveAt(leftSibling.Children.Count - 1);
                }
            } else if (rightSibling != null && rightSibling.Entries.Count > _degree - 1) {
                // right sibling has a node to spare, so this moves one node from right sibling 
                // into parent's node and one node from parent into this current node ("child")
                childNode.Entries.Add(parentNode.Entries[subtreeIndexInNode]);
                parentNode.Entries[subtreeIndexInNode] = rightSibling.Entries.First();
                rightSibling.Entries.RemoveAt(0);

                if (!rightSibling.IsLeaf) {
                    childNode.Children.Add(rightSibling.Children.First());
                    rightSibling.Children.RemoveAt(0);
                }
            } else {
                // this block merges either left or right sibling into the current node "child"
                if (leftSibling != null) {
                    childNode.Entries.Insert(0, parentNode.Entries[subtreeIndexInNode]);
                    var oldEntries = childNode.Entries;
                    childNode.Entries = leftSibling.Entries;
                    childNode.Entries.AddRange(oldEntries);
                    if (!leftSibling.IsLeaf) {
                        var oldChildren = childNode.Children;
                        childNode.Children = leftSibling.Children;
                        childNode.Children.AddRange(oldChildren);
                    }

                    parentNode.Children.RemoveAt(leftIndex);
                    parentNode.Entries.RemoveAt(subtreeIndexInNode);
                } else {
                    Debug.Assert(rightSibling != null, "Node should have at least one sibling");
                    childNode.Entries.Add(parentNode.Entries[subtreeIndexInNode]);
                    childNode.Entries.AddRange(rightSibling.Entries);
                    if (!rightSibling.IsLeaf) {
                        childNode.Children.AddRange(rightSibling.Children);
                    }

                    parentNode.Children.RemoveAt(rightIndex);
                    parentNode.Entries.RemoveAt(subtreeIndexInNode);
                }
            }
        }

        // at this point, we know that "child" has at least "degree" nodes, so we can
        // move on - this guarantees that if any node needs to be removed from it to
        // guarantee BTree's property, we will be fine with that
        DeleteInternal(childNode, key);
    }

    /// <summary>
    /// Helper method that deletes key from a node that contains it, be this
    /// node a leaf node or an internal node.
    /// </summary>
    /// <param name="node">Node that contains the key.</param>
    /// <param name="key">Key to be deleted.</param>
    /// <param name="keyIndexInNode">Index of key within the node.</param>
    private void DeleteKeyFromNode(Node node, TKey key, int keyIndexInNode) {
        // if leaf, just remove it from the list of entries (we're guaranteed to have
        // at least "degree" # of entries, to BTree property is maintained
        if (node.IsLeaf) {
            node.Entries.RemoveAt(keyIndexInNode);
            return;
        }

        var predecessorChild = node.Children[keyIndexInNode];
        if (predecessorChild.Entries.Count >= _degree) {
            var predecessor = DeletePredecessor(predecessorChild);
            node.Entries[keyIndexInNode] = predecessor;
        } else {
            var successorChild = node.Children[keyIndexInNode + 1];
            if (successorChild.Entries.Count >= _degree) {
                var successor = DeleteSuccessor(predecessorChild);
                node.Entries[keyIndexInNode] = successor;
            } else {
                predecessorChild.Entries.Add(node.Entries[keyIndexInNode]);
                predecessorChild.Entries.AddRange(successorChild.Entries);
                predecessorChild.Children.AddRange(successorChild.Children);

                node.Entries.RemoveAt(keyIndexInNode);
                node.Children.RemoveAt(keyIndexInNode + 1);

                DeleteInternal(predecessorChild, key);
            }
        }
    }

    /// <summary>
    /// Helper method that deletes a predecessor key (i.e. rightmost key) for a given node.
    /// </summary>
    /// <param name="node">Node for which the predecessor will be deleted.</param>
    /// <returns>Predecessor entry that got deleted.</returns>
    private static Entry DeletePredecessor(Node node) {
        if (node.IsLeaf) {
            var result = node.Entries[^1];
            node.Entries.RemoveAt(node.Entries.Count - 1);
            return result;
        }
        return DeletePredecessor(node.Children.Last());
    }

    /// <summary>
    /// Helper method that deletes a successor key (i.e. leftmost key) for a given node.
    /// </summary>
    /// <param name="node">Node for which the successor will be deleted.</param>
    /// <returns>Successor entry that got deleted.</returns>
    private static Entry DeleteSuccessor(Node node) {
        if (node.IsLeaf) {
            var result = node.Entries[0];
            node.Entries.RemoveAt(0);
            return result;
        }
        return DeletePredecessor(node.Children.First());
    }

    /// <summary>
    /// Helper method that searches for a given key.
    /// </summary>
    /// <param name="node">Node used to start the search.</param>
    /// <param name="key">Key to be searched.</param>
    /// <returns>Entry object with key information if found, null otherwise.</returns>
    private bool TrySearchInternal(Node node, TKey key, [MaybeNullWhen(false)] out TValue value) {
        int i = node.Entries.TakeWhile(entry => _comparer.Compare(key, entry.Key) > 0).Count();
        if (i < node.Entries.Count && _comparer.Compare(node.Entries[i].Key, key) == 0) {
            value = node.Entries[i].Value;
            return true;
        }
        if (node.IsLeaf) {
            value = default;
            return false;
        }
        return TrySearchInternal(node.Children[i], key, out value);
    }

    /// <summary>
    /// Helper method that splits a full node into two nodes.
    /// </summary>
    /// <param name="parentNode">Parent node that contains node to be split.</param>
    /// <param name="nodeToBeSplitIndex">Index of the node to be split within parent.</param>
    /// <param name="nodeToBeSplit">Node to be split.</param>
    private void SplitChild(Node parentNode, int nodeToBeSplitIndex, Node nodeToBeSplit) {
        var newNode = new Node(_degree);

        parentNode.Entries.Insert(nodeToBeSplitIndex, nodeToBeSplit.Entries[_degree - 1]);
        parentNode.Children.Insert(nodeToBeSplitIndex + 1, newNode);

        //newNode.Entries.AddRange(nodeToBeSplit.Entries.GetRange(_degree, _degree - 1));
        var entries = CollectionsMarshal.AsSpan(nodeToBeSplit.Entries).Slice(_degree, _degree - 1);
        newNode.Entries.AddRange(entries);

        // remove also Entries[Degree - 1], which is the one to move up to the parent
        nodeToBeSplit.Entries.RemoveRange(_degree - 1, _degree);

        if (!nodeToBeSplit.IsLeaf) {
            //newNode.Children.AddRange(nodeToBeSplit.Children.GetRange(_degree, _degree));
            var children = CollectionsMarshal.AsSpan(nodeToBeSplit.Children).Slice(_degree, _degree);
            newNode.Children.AddRange(children);
            nodeToBeSplit.Children.RemoveRange(_degree, _degree);
        }
    }

    private void InsertNonFull(Node node, TKey key, TValue value) {
        int positionToInsert = node.Entries.TakeWhile(entry => _comparer.Compare(key, entry.Key) >= 0).Count();

        // leaf node
        if (node.IsLeaf) {
            node.Entries.Insert(positionToInsert, new Entry(key, value));
            return;
        }
        // non-leaf
        var child = node.Children[positionToInsert];
        if (HasReachedMaxEntries(child)) {
            SplitChild(node, positionToInsert, child);
            if (_comparer.Compare(key, node.Entries[positionToInsert].Key) > 0) {
                positionToInsert++;
            }
        }
        InsertNonFull(node.Children[positionToInsert], key, value);
    }

    private bool HasReachedMinEntries(Node node) => node.Entries.Count == _degree - 1;

    private bool HasReachedMaxEntries(Node node) => node.Entries.Count == (2 * _degree) - 1;
}
