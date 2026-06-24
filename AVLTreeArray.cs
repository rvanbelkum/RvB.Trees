using System.Collections;
using System.Diagnostics.CodeAnalysis;
using System.Text;

namespace RvB.Trees;

public class AVLTreeArray<TKey, TValue> : IEnumerable<(TKey Key, TValue? Value)>, IAVLTree<TKey, TValue> {
    const uint NoIndex = uint.MaxValue;
    const int MinCapacity = 8;

    private struct Node : IEquatable<Node> {
        public TKey Key;
        public TValue? Value;
        public uint Parent;
        public uint LeftChild;
        public uint RightChild;
        public int Balance;

        public readonly bool Equals(Node other) {
            if ((Key == null && other.Key == null) || (Key != null && Key.Equals(other.Key))) {
                if (Value is null)
                    return other.Value is null;
                return Value.Equals(other.Value);
            }
            return false;
        }

        public override readonly bool Equals(object? obj)
            => obj is Node node && Equals(node);

        public override readonly string ToString()
            => string.Format($"({Key} {Value})");

        public override readonly int GetHashCode()
            => HashCode.Combine(Key, Value);
    }

    private uint _root;
    private Node[] _nodes;
    private uint _nextIndex;
    private readonly IComparer<TKey> _comparer;

    public AVLTreeArray() : this(0, null) { }

    public AVLTreeArray(int capacity) : this(capacity, null) { }

    public AVLTreeArray(IComparer<TKey> comparer) : this(0, comparer) { }

    public AVLTreeArray(int capacity, IComparer<TKey>? comparer = null) {
        capacity = int.Max(capacity, MinCapacity);
        _root = NoIndex;
        _nodes = new Node[capacity];
        _comparer = comparer ?? Comparer<TKey>.Default;
    }

    /// <summary>
    /// Tree indexer.
    /// </summary>
    public TValue? this[TKey key] {
        get {
            if (!TryGetValue(key, out var result)) {
                throw new KeyNotFoundException();
            }
            return result;
        }
        set => Insert(key, value);
    }

    ///<summary>
    ///If there is a node with the given key, we set the result parameter with its value and return true,
    ///otherwise return false, and set the result parameter to its default value.
    ///</summary>
    public bool TryGetValue(TKey key, [MaybeNullWhen(false)] out TValue? result) {
        var current = _root;
        while (current != NoIndex) {
            ref var currentNode = ref _nodes[current];
            var compare = _comparer.Compare(currentNode.Key, key);
            if (compare <= -1) {
                current = currentNode.RightChild;
            } else if (compare >= 1) {
                current = currentNode.LeftChild;
            } else {
                result = currentNode.Value;
                return true;
            }
        }
        result = default;
        return false;
    }

    /// <summary>
    /// Checks if a node with the given key exists in the tree.
    /// </summary>
    public bool ContainsKey(TKey key) {
        return TryGetValue(key, out _);
    }

    /// <summary>
    /// Inserts the Key-Value pair node in the tree.
    /// </summary>
    public void Insert(TKey key, TValue? value) {
        ref var refValue = ref GetValueRefOrAddDefault(key, out _);
        refValue = value;
        return;
    }


    private uint GetNextIndex() {
        if (_nextIndex == _nodes.Length) {
            var newSize = _nodes.Length << 1;
            Array.Resize(ref _nodes, newSize);
        }
        return _nextIndex++;
    }

    private ref Node CreateNode(TKey key, uint parent, out uint index) {
        index = GetNextIndex();
        ref var newNode = ref _nodes[index];
        newNode.Key = key;
        newNode.Value = default;
        newNode.Parent = parent;
        newNode.LeftChild = newNode.RightChild = NoIndex;
        newNode.Balance = 0;
        return ref newNode;
    }

    public ref TValue? GetValueRefOrAddDefault(TKey key, out bool exists) {
        if (_root == NoIndex) {
            ref var newNode = ref CreateNode(key, NoIndex, out var newNodeIndex);
            _root = newNodeIndex;
            exists = false;
            return ref newNode.Value;
        }
        var nodeIndex = _root;
        while (true) {
            ref var node = ref _nodes[nodeIndex];
            var compare = _comparer.Compare(node.Key, key);
            if (compare <= -1) {
                if (node.RightChild == NoIndex) {
                    ref var newNode = ref CreateNode(key, nodeIndex, out var newNodeIndex);
                    node.RightChild = newNodeIndex;
                    // Since we insert the node in the right child of the current node, the height of the right subtree
                    // increases, so the difference height(left-subtree) - height(right-subtree) decreases by 1.
                    InsertBalanceTree(nodeIndex, -1);
                    exists = false;
                    return ref newNode.Value;
                } else {
                    nodeIndex = node.RightChild;
                }
            } else if (compare >= 1) {
                if (node.LeftChild == NoIndex) {
                    ref var newNode = ref CreateNode(key, nodeIndex, out var newNodeIndex);
                    node.LeftChild = newNodeIndex;
                    // Since we insert the node in the left child of the current node, the height of the left subtree
                    // increases, so the difference height(left-subtree) - height(right-subtree) increases by 1.
                    InsertBalanceTree(nodeIndex, 1);
                    exists = false;
                    return ref newNode.Value;
                } else {
                    nodeIndex = node.LeftChild;
                }
            } else {
                exists = true;
                return ref node.Value;
            }
        }
    }

    /// <summary>
    /// Clears the tree.
    /// </summary>
    public void Clear() {
        _root = NoIndex;
        _nextIndex = 0;
    }

    /// <summary>
    /// Adjusts the balance factors for affected tree nodes.
    /// </summary>
    private void InsertBalanceTree(uint nodeIndex, int addBalance) {
        while (nodeIndex != NoIndex) {
            ref var node = ref _nodes[nodeIndex];

            // Add the new balance value to the current node balance.
            node.Balance += addBalance;
            if (node.Balance == 0) {
                // If the balance was -1 or +1, the tree is still balanced so we don't have to balance it further
                break;
            } else if (node.Balance == 2) {
                // height(left-subtree) - height(right-subtree) == 2
                if (_nodes[node.LeftChild].Balance == 1) {
                    RotateLeftLeft(nodeIndex, ref node);
                } else {
                    RotateLeftRight(nodeIndex, ref node);
                }
                break;
            } else if (node.Balance == -2) {
                // height(left-subtree) - height(right-subtree) == -2
                if (_nodes[node.RightChild].Balance == -1) {
                    RotateRightRight(nodeIndex, ref node);
                } else {
                    RotateRightLeft(nodeIndex, ref node);
                }
                break;
            }
            if (node.Parent != NoIndex) {
                if (_nodes[node.Parent].LeftChild == nodeIndex) {
                    // If the current node is the left child of the parent node we need to increase the height of the parent node. 
                    addBalance = 1;
                } else {
                    // If it is the right child, we decrease the height of the parent node
                    addBalance = -1;
                }
            }
            nodeIndex = node.Parent;
        }
    }

    /// <summary>
    /// Makes right-right rotation.
    /// </summary>
    private void RotateRightRight(uint nodeIndex, ref Node node) {
        var rightChild = node.RightChild;
        var rightLeftChild = NoIndex;
        var parent = node.Parent;

        if (rightChild != NoIndex) {
            rightLeftChild = _nodes[rightChild].LeftChild;
            ref var rightChildNode = ref _nodes[rightChild];
            rightChildNode.Parent = parent;
            rightChildNode.LeftChild = nodeIndex;
            rightChildNode.Balance += 1;
            node.Balance = -rightChildNode.Balance;
        }

        node.RightChild = rightLeftChild;
        node.Parent = rightChild;

        if (rightLeftChild != NoIndex) {
            ref var rightLeftChildNode = ref _nodes[rightLeftChild];
            rightLeftChildNode.Parent = nodeIndex;
        }
        if (nodeIndex == _root) {
            _root = rightChild;
            return;
        }
        ref var parentNode = ref _nodes[parent];
        if (parentNode.RightChild == nodeIndex) {
            parentNode.RightChild = rightChild;
        } else {
            parentNode.LeftChild = rightChild;
        }
    }

    /// <summary>
    /// Makes left-left rotation.
    /// </summary>
    private void RotateLeftLeft(uint nodeIndex, ref Node node) {
        var leftChild = node.LeftChild;
        var leftRightChild = NoIndex;
        var parent = node.Parent;

        if (leftChild != NoIndex) {
            leftRightChild = _nodes[leftChild].RightChild;
            ref var leftChildNode = ref _nodes[leftChild];
            leftChildNode.Parent = parent;
            leftChildNode.RightChild = nodeIndex;
            leftChildNode.Balance -= 1;
            node.Balance = -leftChildNode.Balance;
        }

        node.Parent = leftChild;
        node.LeftChild = leftRightChild;

        if (leftRightChild != NoIndex) {
            ref var leftRightChildNode = ref _nodes[leftRightChild];
            leftRightChildNode.Parent = nodeIndex;
        }

        if (nodeIndex == _root) {
            _root = leftChild;
            return;
        }
        ref var parentNode = ref _nodes[parent];
        if (parentNode.LeftChild == nodeIndex) {
            parentNode.LeftChild = leftChild;
        } else {
            parentNode.RightChild = leftChild;
        }
    }

    /// <summary>
    /// Makes right-left rotation.
    /// </summary>
    private void RotateRightLeft(uint nodeIndex, ref Node node) {
        var rightChild = node.RightChild;
        var rightLeftChild = NoIndex;
        var rightLeftRightChild = NoIndex;

        if (rightChild != NoIndex) {
            rightLeftChild = _nodes[rightChild].LeftChild;
        }
        if (rightLeftChild != NoIndex) {
            rightLeftRightChild = _nodes[rightLeftChild].RightChild;
        }

        node.RightChild = rightLeftChild;

        if (rightLeftChild != NoIndex) {
            ref var rightLeftChildNode = ref _nodes[rightLeftChild];
            rightLeftChildNode.Parent = nodeIndex;
            rightLeftChildNode.RightChild = rightChild;
            rightLeftChildNode.Balance -= 1;
        }
        if (rightChild != NoIndex) {
            ref var rightChildNode = ref _nodes[rightChild];
            rightChildNode.Parent = rightLeftChild;
            rightChildNode.LeftChild = rightLeftRightChild;
            rightChildNode.Balance -= 1;
        }
        if (rightLeftRightChild != NoIndex) {
            ref var rightLeftRightChildNode = ref _nodes[rightLeftRightChild];
            rightLeftRightChildNode.Parent = rightChild;
        }
        RotateRightRight(nodeIndex, ref node);
    }

    /// <summary>
    /// Makes left-right rotation.
    /// </summary>
    private void RotateLeftRight(uint nodeIndex, ref Node node) {
        var leftChild = node.LeftChild;
        var leftRightChild = _nodes[leftChild].RightChild;
        var leftRightLeftChild = NoIndex;

        if (leftRightChild != NoIndex) {
            leftRightLeftChild = _nodes[leftRightChild].LeftChild;
        }
        node.LeftChild = leftRightChild;
        if (leftRightChild != NoIndex) {
            ref var leftRightChildNode = ref _nodes[leftRightChild];
            leftRightChildNode.Parent = nodeIndex;
            leftRightChildNode.LeftChild = leftChild;
            leftRightChildNode.Balance += 1;
        }
        if (leftChild != NoIndex) {
            ref var leftChildNode = ref _nodes[leftChild];
            leftChildNode.Parent = leftRightChild;
            leftChildNode.RightChild = leftRightLeftChild;
            leftChildNode.Balance += 1;
        }
        if (leftRightLeftChild != NoIndex) {
            ref var leftRightLeftChildNode = ref _nodes[leftRightLeftChild];
            leftRightLeftChildNode.Parent = leftChild;
        }
        RotateLeftLeft(nodeIndex, ref node);
    }

    /// <summary>
    /// Delets the node from the tree with the given key.
    /// </summary>
    public void Delete(TKey key) {
        var nodes = _nodes;
        var currentIndex = _root;
        while (currentIndex != NoIndex) {
            ref var currentNode = ref nodes[currentIndex];
            var compare = _comparer.Compare(currentNode.Key, key);
            if (compare == -1) {
                currentIndex = currentNode.RightChild;
                continue;
            } else if (compare == 1) {
                currentIndex = currentNode.LeftChild;
                continue;
            }
            // Found the key.
            if (currentNode.LeftChild == NoIndex && currentNode.RightChild == NoIndex) {
                if (currentIndex == _root) {
                    _root = NoIndex;
                    break;
                }
                ref var parentNode = ref nodes[currentNode.Parent];
                if (parentNode.RightChild == currentIndex) {
                    parentNode.RightChild = NoIndex;
                    DeleteBalanceTree(currentNode.Parent, ref parentNode, 1);
                } else {
                    parentNode.LeftChild = NoIndex;
                    DeleteBalanceTree(currentNode.Parent, ref parentNode, -1);
                }
            } else if (currentNode.LeftChild != NoIndex) {
                // Get the biggest node from the left subtree.
                var rightMostIndex = currentNode.LeftChild;
                ref var rightMostNode = ref nodes[rightMostIndex];
                while (rightMostNode.RightChild != NoIndex) {
                    rightMostIndex = rightMostNode.RightChild;
                    rightMostNode = ref nodes[rightMostIndex];
                }
                ReplaceNodes(ref currentNode, rightMostIndex, ref rightMostNode);
                DeleteBalanceTree(rightMostNode.Parent, ref nodes[rightMostNode.Parent], 1);
            } else {
                // Get the smallest node from the right subtree.
                var leftMostIndex = currentNode.RightChild;
                ref var leftMostNode = ref nodes[leftMostIndex];
                while (leftMostNode.LeftChild != NoIndex) {
                    leftMostIndex = leftMostNode.LeftChild;
                    leftMostNode = ref nodes[leftMostIndex];
                }
                ReplaceNodes(ref currentNode, leftMostIndex, ref leftMostNode);
                DeleteBalanceTree(leftMostNode.Parent, ref nodes[leftMostNode.Parent], -1);
            }
            break;
        }
    }

    /// <summary>
    /// Replaces two nodes and adjusts the children and parent connections.
    /// </summary>
    private void ReplaceNodes(ref Node sourceNode, uint subtreeNodeIndex, ref Node subtreeNode) {
        sourceNode.Key = subtreeNode.Key;
        sourceNode.Value = subtreeNode.Value;

        if (subtreeNode.Parent != NoIndex) {
            ref var subtreeNodeParent = ref _nodes[subtreeNode.Parent];
            if (subtreeNode.LeftChild != NoIndex) {
                ref var leftChildNode = ref _nodes[subtreeNode.LeftChild];
                leftChildNode.Parent = subtreeNode.Parent;
                if (subtreeNodeParent.LeftChild == subtreeNodeIndex) {
                    subtreeNodeParent.LeftChild = subtreeNode.LeftChild;
                } else {
                    subtreeNodeParent.RightChild = subtreeNode.LeftChild;
                }
            } else if (subtreeNode.RightChild != NoIndex) {
                ref var rightChildNode = ref _nodes[subtreeNode.RightChild];
                rightChildNode.Parent = subtreeNode.Parent;
                if (subtreeNodeParent.LeftChild == subtreeNodeIndex) {
                    subtreeNodeParent.LeftChild = subtreeNode.RightChild;
                } else {
                    subtreeNodeParent.RightChild = subtreeNode.RightChild;
                }
            } else {
                if (subtreeNodeParent.LeftChild == subtreeNodeIndex) {
                    subtreeNodeParent.LeftChild = NoIndex;
                } else {
                    subtreeNodeParent.RightChild = NoIndex;
                }
            }
        }
    }

    /// <summary>
    /// Adjusts the balance factors of the tree nodes, after deleting a node.
    /// </summary>
    private void DeleteBalanceTree(uint nodeIndex, ref Node node, int addBalance) {
        while (nodeIndex != NoIndex) {
            //ref var node = ref _nodes[nodeIndex];
            node.Balance += addBalance;

            if (node.Balance == 2) {
                if (node.LeftChild != NoIndex && _nodes[node.LeftChild].Balance >= 0) {
                    RotateLeftLeft(nodeIndex, ref node);
                    if (node.Balance == -1) {
                        return;
                    }
                } else {
                    RotateLeftRight(nodeIndex, ref node);
                }
            } else if (node.Balance == -2) {
                if (node.RightChild != NoIndex && _nodes[node.RightChild].Balance <= 0) {
                    RotateRightRight(nodeIndex, ref node);
                    if (node.Balance == 1) {
                        return;
                    }
                } else {
                    RotateRightLeft(nodeIndex, ref node);
                }
            } else if (node.Balance != 0) {
                return;
            }
            var parentIndex = node.Parent;
            if (parentIndex == NoIndex) {
                break;
            }
            node = ref _nodes[parentIndex];
            if (node.LeftChild == nodeIndex) {
                addBalance = -1;
            } else {
                addBalance = 1;
            }
            nodeIndex = parentIndex;
        }
    }

    public static bool operator ==(AVLTreeArray<TKey, TValue> a, AVLTreeArray<TKey, TValue> b)
        => Equals(a, b);

    public static bool operator !=(AVLTreeArray<TKey, TValue> a, AVLTreeArray<TKey, TValue> b)
        => !Equals(a, b);

    //Traverses the tree in pre-order.
    public IEnumerator<(TKey Key, TValue? Value)> GetEnumerator() {
        if (_root != NoIndex) {
            Queue<uint> queue = [];
            queue.Enqueue(_root);

            while (queue.TryDequeue(out var nodeIndex)) {
                var node = _nodes[nodeIndex];
                if (node.LeftChild != NoIndex) {
                    queue.Enqueue(node.LeftChild);
                }
                if (node.RightChild != NoIndex) {
                    queue.Enqueue(node.RightChild);
                }
                yield return (node.Key, node.Value);
            }
        }
    }

    IEnumerator IEnumerable.GetEnumerator()
        => GetEnumerator();

    public override string ToString() {
        var result = new StringBuilder();

        Stack<uint> stack = [];
        if (_root != NoIndex) {
            stack.Push(_root);
            while (stack.TryPop(out var nodeIndex)) {
                ref var node = ref _nodes[nodeIndex];
                if (node.Parent == NoIndex) {
                    result.Append($"{node} is root.");
                } else if (_nodes[node.Parent].RightChild == nodeIndex) {
                    result.Append($" {_nodes[node.Parent]} has right child: {node}.");
                } else {
                    result.Append($" {_nodes[node.Parent]} has left child: {node}.");
                }
                if (node.RightChild != NoIndex) {
                    stack.Push(node.RightChild);
                }
                if (node.LeftChild != NoIndex) {
                    stack.Push(node.LeftChild);
                }
            }
        }
        return result.ToString();
    }

    /// <summary>
    /// Checks if every node in the current tree matches the corresponding node in the other tree.
    /// </summary>
    public override bool Equals(object? obj) {
        if (obj is not AVLTreeArray<TKey, TValue> tree) {
            return false;
        } else if (_root == NoIndex || tree._root == NoIndex) {
            return _root == NoIndex && tree._root == NoIndex;
        } else {
            Queue<(uint, uint)> queue = [];

            queue.Enqueue((_root, tree._root));
            while (queue.TryDequeue(out var nodePair)) {
                var (nodeIndex1, nodeIndex2) = nodePair;
                ref var node1 = ref _nodes[nodeIndex1];
                ref var node2 = ref _nodes[nodeIndex2];
                if (!node1.Equals(node2)) {
                    return false;
                } else if ((node1.LeftChild == NoIndex) != (node2.LeftChild == NoIndex)) {
                    return false;
                } else if ((node1.RightChild == NoIndex) != (node2.RightChild != NoIndex)) {
                    return false;
                }
                if (node1.LeftChild != NoIndex /*&& node2.LeftChild != NoIndex*/) {
                    queue.Enqueue((node1.LeftChild, node2.LeftChild));
                }
                if (node1.RightChild != NoIndex /*&& node2.RightChild != NoIndex*/) {
                    queue.Enqueue((node1.RightChild, node2.RightChild));
                }
            }
            return true;
        }
    }

    /// <summary>
    ///Just XORs all hash codes of the nodes using pre-order traversal.
    /// </summary>
    public override int GetHashCode() {
        if (_root == NoIndex) {
            return 0;
        }
        int treeHashCode = 0;
        Queue<uint> queue = [];

        queue.Enqueue(_root);
        while (queue.TryDequeue(out var nodeIndex)) {
            ref var node = ref _nodes[nodeIndex];
            treeHashCode ^= node.GetHashCode();
            if (node.LeftChild != NoIndex) {
                queue.Enqueue(node.LeftChild);
            }
            if (node.RightChild != NoIndex) {
                queue.Enqueue(node.RightChild);
            }
        }
        return treeHashCode;
    }
}
