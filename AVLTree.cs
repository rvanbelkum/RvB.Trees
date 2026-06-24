using System.Collections;
using System.Diagnostics.CodeAnalysis;
using System.Text;

namespace RvB.Trees;

public partial class AVLTree<TKey, TValue> : IEnumerable<(TKey Key, TValue? Value)>, IAVLTree<TKey, TValue> where TKey : notnull {
    private class AVLNode : IEquatable<AVLNode> {
        public TKey Key { get; internal set; }

        public TValue? Value;

        public AVLNode? Parent { get; set; }

        public AVLNode? LeftChild { get; set; }

        public AVLNode? RightChild { get; set; }

        public int Balance { get; set; }

        public AVLNode(TKey key, TValue? value, AVLNode? parent) {
            Key = key;
            Value = value;
            LeftChild = RightChild  = null;
            Parent = parent;
            Balance = 0;
        }

        public AVLNode(TKey key, TValue? value) : this(key, value, null) { }

        //Two nodes are equal if their both keys and values match.
        public bool Equals(AVLNode? other) {
            if (other is not null && Key.Equals(other.Key)) {
                if (Value is null)
                    return other.Value is null;
                return Value.Equals(other.Value);
            }
            return false;
        }

        public override bool Equals(object? obj)
            => obj is AVLNode node && Equals(node);

        public override string ToString()
            => string.Format($"({Key} {Value})");

        public override int GetHashCode()
            => HashCode.Combine(Key, Value);
    }

    private AVLNode? _root;
    private readonly IComparer<TKey> _comparer;

    public AVLTree(IComparer<TKey>? comparer = null) {
        _root = null;
        _comparer = comparer ?? Comparer<TKey>.Default;
    }

    /// <summary>
    /// Tree indexer.
    /// </summary>
    public TValue? this[TKey key] {
        set {
            Insert(key, value);
        }
        get {
            //If the key is not found, we cannot modify it's value.
            if (!TryGetValue(key, out var result)) {
                throw new KeyNotFoundException();
            }
            return result;
        }
    }

    ///<summary>
    ///If there is a node with the given key, we set the result parameter with its value and return true,
    ///otherwise return false, and set the result parameter to its default value.
    ///</summary>
    public bool TryGetValue(TKey key, [MaybeNullWhen(false)] out TValue? result) {
        var current = _root;
        while (current is not null) {
            var compare = _comparer.Compare(current.Key, key);
            if (compare <= -1) {
                current = current.RightChild;
            } else if (compare >= 1) {
                current = current.LeftChild;
            } else {
                result = current.Value;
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

    public ref TValue? GetValueRefOrAddDefault(TKey key, out bool exists) {
        if (_root is null) {
            _root = new AVLNode(key, default);
            exists = false;
            return ref _root.Value;
        }
        var currentNode = _root;
        while (true) {
            var compare = _comparer.Compare(currentNode.Key, key);
            if (compare <= -1) {
                if (currentNode.RightChild is null) {
                    var node = new AVLNode(key, default, currentNode);
                    currentNode.RightChild = node;
                    /*
                     * Since we insert the node in the right child of the current node, the height of the
                     * right subtree increases, so the difference 
                     * height(left-subtree) - height(right-subtree) decreases by 1.
                     */
                    InsertBalanceTree(currentNode, -1);
                    exists = false;
                    return ref node.Value;
                } else {
                    currentNode = currentNode.RightChild;
                }
            } else if (compare >= 1) {
                if (currentNode.LeftChild is null) {
                    var node = new AVLNode(key, default, currentNode);
                    currentNode.LeftChild = node;
                    /*
                     * Since we insert the node in the left child of the current node, the height of the
                     * left subtree increases, so the difference 
                     * height(left-subtree) - height(right-subtree) increases by 1.
                     */
                    InsertBalanceTree(currentNode, 1);
                    exists = false;
                    return ref node.Value;
                } else {
                    currentNode = currentNode.LeftChild;
                }
            } else {
                exists = true;
                return ref currentNode.Value;
            }
        }
    }

    /// <summary>
    /// Clears the tree.
    /// </summary>
    public void Clear() {
        _root = null;
    }

    /// <summary>
    /// Adjusts the balance factors for affected tree nodes.
    /// </summary>
    private void InsertBalanceTree(AVLNode? node, int addBalance) {
        while (node is not null) {
            //Add the new balance value to the current node balance.
            node.Balance += addBalance;

            if (node.Balance == 0) {
                /*
                 * If the balance was -1 or +1, the tree is still balanced so
                 * we don't have to balanced it further
                */
                break;
            } else if (node.Balance == 2) {
                //If the height(left-subtree) - height(right-subtree) == 2
                if (node.LeftChild!.Balance == 1) {
                    RotateLeftLeft(node);
                } else {
                    RotateLeftRight(node);
                }
                break;
            } else if (node.Balance == -2) {
                //If the height(left-subtree) - height(right-subtree) == -2
                if (node.RightChild!.Balance == -1) {
                    RotateRightRight(node);
                } else {
                    RotateRightLeft(node);
                }
                break;
            }
            if (node.Parent is not null) {
                if (node.Parent.LeftChild == node) {
                    /*
                     * If the current node is the left child of the parent node
                     * we need to increase the height of the parent node. 
                     */
                    addBalance = 1;
                } else {
                    /*
                     * If it is the right child, we decrease the height of the parent node
                     */
                    addBalance = -1;
                }
            }
            node = node.Parent;
        }
    }

    /// <summary>
    /// Makes right-right rotation.
    /// </summary>
    private void RotateRightRight(AVLNode node) {
        AVLNode? rightChild = node.RightChild;
        AVLNode? rightLeftChild = null;
        AVLNode? parent = node.Parent;

        if (rightChild is not null) {
            rightLeftChild = rightChild.LeftChild;
            rightChild.Parent = parent;
            rightChild.LeftChild = node;
            rightChild.Balance++;
            node.Balance = -rightChild.Balance;
        }

        node.RightChild = rightLeftChild;
        node.Parent = rightChild;

        if (rightLeftChild is not null) {
            rightLeftChild.Parent = node;
        }
        if (node == _root) {
            _root = rightChild;
        } else if (parent!.RightChild == node) {
            parent.RightChild = rightChild;
        } else {
            parent.LeftChild = rightChild;
        }
    }


    /// <summary>
    /// Makes left-left rotation.
    /// </summary>
    private void RotateLeftLeft(AVLNode node) {
        AVLNode? leftChild = node.LeftChild;
        AVLNode? leftRightChild = null;
        AVLNode? parent = node.Parent;

        if (leftChild is not null) {
            leftRightChild = leftChild.RightChild;
            leftChild.Parent = parent;
            leftChild.RightChild = node;
            leftChild.Balance--;
            node.Balance = -leftChild.Balance;
        }

        node.Parent = leftChild;
        node.LeftChild = leftRightChild;

        if (leftRightChild is not null) {
            leftRightChild.Parent = node;
        }

        if (node == _root) {
            _root = leftChild;
        } else if (parent!.LeftChild == node) {
            parent.LeftChild = leftChild;
        } else {
            parent.RightChild = leftChild;
        }
    }

    /// <summary>
    /// Makes right-left rotation.
    /// </summary>
    private void RotateRightLeft(AVLNode node) {
        AVLNode? rightChild = node.RightChild;
        AVLNode? rightLeftChild = null;
        AVLNode? rightLeftRightChild = null;

        if (rightChild is not null) {
            rightLeftChild = rightChild.LeftChild;
        }
        if (rightLeftChild is not null) {
            rightLeftRightChild = rightLeftChild.RightChild;
        }

        node.RightChild = rightLeftChild;

        if (rightLeftChild is not null) {
            rightLeftChild.Parent = node;
            rightLeftChild.RightChild = rightChild;
            rightLeftChild.Balance--;
        }
        if (rightChild is not null) {
            rightChild.Parent = rightLeftChild;
            rightChild.LeftChild = rightLeftRightChild;
            rightChild.Balance--;
        }
        if (rightLeftRightChild is not null) {
            rightLeftRightChild.Parent = rightChild;
        }
        RotateRightRight(node);
    }

    /// <summary>
    /// Makes left-right rotation.
    /// </summary>
    private void RotateLeftRight(AVLNode node) {
        AVLNode? leftChild = node.LeftChild;
        AVLNode? leftRightChild = leftChild!.RightChild;
        AVLNode? leftRightLeftChild = null;

        if (leftRightChild is not null) {
            leftRightLeftChild = leftRightChild.LeftChild;
        }
        node.LeftChild = leftRightChild;
        if (leftRightChild is not null) {
            leftRightChild.Parent = node;
            leftRightChild.LeftChild = leftChild;
            leftRightChild.Balance++;
        }
        if (leftChild is not null) {
            leftChild.Parent = leftRightChild;
            leftChild.RightChild = leftRightLeftChild;
            leftChild.Balance++;
        }
        if (leftRightLeftChild is not null) {
            leftRightLeftChild.Parent = leftChild;
        }
        RotateLeftLeft(node);
    }

    /// <summary>
    /// Delets the node from the tree with the given key.
    /// </summary>
    public void Delete(TKey key) {
        AVLNode? current = _root;
        while (current is not null) {
            var compare = _comparer.Compare(current.Key, key);
            if (compare == -1) {
                current = current.RightChild;
            } else if (compare == 1) {
                current = current.LeftChild;
            } else {
                //Found the key.
                if (current.LeftChild is null && current.RightChild is null) {
                    if (current == _root) {
                        _root = null;
                    } else if (current.Parent!.RightChild == current) {
                        current.Parent.RightChild = null;
                        DeleteBalanceTree(current.Parent, 1);
                    } else {
                        current.Parent.LeftChild = null;
                        DeleteBalanceTree(current.Parent, -1);
                    }
                } else if (current.LeftChild is not null) {
                    //Get the biggest node from the left subtree.
                    AVLNode rightMost = current.LeftChild;
                    while (rightMost.RightChild is not null) {
                        rightMost = rightMost.RightChild;
                    }
                    ReplaceNodes(current, rightMost);
                    DeleteBalanceTree(rightMost.Parent!, 1);
                } else {
                    //Get the smallest node from the right subtree.
                    AVLNode leftMost = current.RightChild!;
                    while (leftMost.LeftChild is not null) {
                        leftMost = leftMost.LeftChild;
                    }
                    ReplaceNodes(current, leftMost);
                    DeleteBalanceTree(leftMost.Parent!, -1);
                }
                break;
            }
        }
    }

    /// <summary>
    /// Replaces two nodes and adjusts the children and parent connections.
    /// </summary>
    private static void ReplaceNodes(AVLNode sourceNode, AVLNode subtreeNode) {
        sourceNode.Key = subtreeNode.Key;
        sourceNode.Value = subtreeNode.Value;

        if (subtreeNode.Parent is not null) {
            if (subtreeNode.LeftChild is not null) {
                subtreeNode.LeftChild.Parent = subtreeNode.Parent;
                if (subtreeNode.Parent.LeftChild == subtreeNode) {
                    subtreeNode.Parent.LeftChild = subtreeNode.LeftChild;
                } else {
                    subtreeNode.Parent.RightChild = subtreeNode.LeftChild;
                }
            } else if (subtreeNode.RightChild is not null) {
                subtreeNode.RightChild.Parent = subtreeNode.Parent;
                if (subtreeNode.Parent.LeftChild == subtreeNode) {
                    subtreeNode.Parent.LeftChild = subtreeNode.RightChild;
                } else {
                    subtreeNode.Parent.RightChild = subtreeNode.RightChild;
                }
            } else {
                if (subtreeNode.Parent.LeftChild == subtreeNode) {
                    subtreeNode.Parent.LeftChild = null;
                } else {
                    subtreeNode.Parent.RightChild = null;
                }
            }
        }
    }

    /// <summary>
    /// Adjusts the balance factors of the tree nodes, after deleting a node.
    /// </summary>
    private void DeleteBalanceTree(AVLNode? node, int addBalance) {
        while (node is not null) {
            node.Balance += addBalance;
            addBalance = node.Balance;

            if (node.Balance == 2) {
                if (node.LeftChild is not null && node.LeftChild.Balance >= 0) {
                    RotateLeftLeft(node);
                    if (node.Balance == -1) {
                        return;
                    }
                } else {
                    RotateLeftRight(node);
                }
            } else if (node.Balance == -2) {
                if (node.RightChild is not null && node.RightChild.Balance <= 0) {
                    RotateRightRight(node);
                    if (node.Balance == 1) {
                        return;
                    }
                } else {
                    RotateRightLeft(node);
                }
            } else if (node.Balance != 0) {
                return;
            }

            AVLNode? parent = node.Parent;
            if (parent is not null) {
                if (parent.LeftChild == node) {
                    addBalance = -1;
                } else {
                    addBalance = 1;
                }
            }
            node = parent;
        }
    }

    public static bool operator ==(AVLTree<TKey, TValue> a, AVLTree<TKey, TValue> b)
        => Equals(a, b);

    public static bool operator !=(AVLTree<TKey, TValue> a, AVLTree<TKey, TValue> b)
        => !Equals(a, b);

    //Traverses the tree in pre-order.
    public IEnumerator<(TKey Key, TValue? Value)> GetEnumerator() {
        if (_root is not null) {
            Queue<AVLNode> queue = [];
            queue.Enqueue(_root);

            while (queue.TryDequeue(out var node)) {
                if (node.LeftChild is not null) {
                    queue.Enqueue(node.LeftChild);
                }
                if (node.RightChild is not null) {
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

        Stack<AVLNode> stack = [];
        if (_root is not null) {
            stack.Push(_root);
            while (stack.TryPop(out var node)) {
                if (node.Parent is null) {
                    result.Append($"{node} is root.");
                } else if (node.Parent.RightChild == node) {
                    result.Append($" {node.Parent} has right child: {node}.");
                } else {
                    result.Append($" {node.Parent} has left child: {node}.");
                }
                if (node.RightChild is not null) {
                    stack.Push(node.RightChild);
                }
                if (node.LeftChild is not null) {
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
        if (obj is not AVLTree<TKey, TValue> tree) {
            return false;
        } else if (_root is null || tree._root is null) {
            return _root is null && tree._root is null;
        } else {
            Queue<(AVLNode, AVLNode)> queue = [];

            queue.Enqueue((_root, tree._root));
            while (queue.TryDequeue(out var nodePair)) {
                var (node1, node2) = nodePair;
                if (!node1.Equals(node2)) {
                    return false;
                } else if (node1.LeftChild is null && node2.LeftChild is not null) {
                    return false;
                } else if (node1.LeftChild is not null && node2.LeftChild is null) {
                    return false;
                } else if (node1.RightChild is null && node2.RightChild is not null) {
                    return false;
                } else if (node1.RightChild is not null && node2.RightChild is null) {
                    return false;
                }
                if (node1.LeftChild is not null && node2.LeftChild is not null) {
                    queue.Enqueue((node1.LeftChild, node2.LeftChild));
                }
                if (node1.RightChild is not null && node2.RightChild is not null) {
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
        if (_root is null) {
            return 0;
        }
        int treeHashCode = 0;
        Queue<AVLNode> queue = [];

        queue.Enqueue(_root);
        while (queue.TryDequeue(out var node)) {
            treeHashCode ^= node.GetHashCode();
            if (node.LeftChild is not null) {
                queue.Enqueue(node.LeftChild);
            }
            if (node.RightChild is not null) {
                queue.Enqueue(node.RightChild);
            }
        }
        return treeHashCode;
    }
}
