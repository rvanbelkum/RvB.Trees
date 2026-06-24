using System.Text;

namespace RvB.Trees;

public enum TreeTraversal {
    DepthFirstPreOrder,
    DepthFirstInOrder,
    DepthFirstPostOrder,
    BreadthFirst
}

public class BinaryTree<T> : ICloneable {
    public class Node : ICloneable {
        private Node? _parent;
        private Node? _left;
        private Node? _right;

        public Node() => Value = default!;

        public Node(T value) => Value = value;

        public T Value { get; set; }

        public bool IsLeaf => Left is null && Right is null;

        public Node? Parent => _parent;

        public Node? Left {
            get => _left;
            set {
                if (value is not null && value.Parent is not null) {
                    throw new ArgumentException("Node already part of a tree");
                }
                if (_left is not null) {
                    _left._parent = null;
                }
                _left = value;
                if (_left is not null) {
                    _left._parent = this;
                }
            }
        }

        public Node? Right {
            get => _right;
            set {
                if (value is not null && value.Parent is not null) {
                    throw new ArgumentException("Node already part of a tree");
                }
                if (_right is not null) {
                    _right._parent = null;
                }
                _right = value;
                if (_right is not null) {
                    _right._parent = this;
                }
            }
        }

        public int Count() {
            var count = 1;
            if (Left is not null)
                count += Left.Count();
            if (Right is not null)
                count += Right.Count();
            return count;
        }

        public void SwapLeftRight() {
            (_left, _right) = (_right, _left);
        }

        public IEnumerable<Node> Traverse(TreeTraversal traversal)
            => traversal switch {
                TreeTraversal.DepthFirstPreOrder => TraversePreOrder(),
                TreeTraversal.DepthFirstInOrder => TraverseInOrder(),
                TreeTraversal.DepthFirstPostOrder => TraversePostOrder(),
                TreeTraversal.BreadthFirst => TraverseBreadthFirst(),
                _ => throw new NotImplementedException()
            };

        public IEnumerable<Node> TraverseInOrder() {
            var stack = new Stack<Node>();
            var curr = this;
            do {
                while (curr is not null) {
                    stack.Push(curr);
                    curr = curr.Left;
                }
                curr = stack.Pop();
                yield return curr;
                curr = curr.Right;
            } while (curr is not null || stack.Count > 0);
        }

        public IEnumerable<Node> TraversePreOrder() {
            var stack = new Stack<Node>();
            stack.Push(this);
            while (stack.TryPop(out var node)) {
                yield return node;
                if (node.Left is not null)
                    stack.Push(node.Left);
                if (node.Right is not null)
                    stack.Push(node.Right);
            }
        }

        public IEnumerable<Node> TraversePostOrder() {
            var stack1 = new Stack<Node>();
            var stack2 = new Stack<Node>();

            stack1.Push(this);
            while (stack1.TryPop(out var node)) {
                stack2.Push(node);
                if (node.Left != null) {
                    stack1.Push(node.Left);
                }
                if (node.Right != null) {
                    stack1.Push(node.Right);
                }
            }
            while (stack2.TryPop(out var node)) {
                yield return node;
            }
        }

        public IEnumerable<Node> TraverseBreadthFirst() {
            var queue = new Queue<Node>();
            queue.Enqueue(this);
            while (queue.TryDequeue(out var node)) {
                yield return node;
                if (node.Left is not null)
                    queue.Enqueue(node.Left);
                if (node.Right is not null)
                    queue.Enqueue(node.Right);
            }
        }

        public override string ToString() {
            StringBuilder sb = new();
            sb.Append("Node: ");
            ToString(sb);
            return sb.ToString();
        }

        internal void ToString(StringBuilder sb) {
            sb.Append($"{{{Value}");
            if (Left is not null && Right is not null) {
                sb.Append(" L=");
                Left?.ToString(sb);
                sb.Append(", R=");
                Right?.ToString(sb);
            } else if (Left is not null) {
                sb.Append(" L=");
                Left?.ToString(sb);
            } else if (Right is not null) {
                sb.Append(" R=");
                Right?.ToString(sb);
            }
            sb.Append('}');
        }

        public override bool Equals(object? obj) {
            if (obj is Node node) {
                if (!EqualityComparer<T>.Default.Equals(Value, node.Value))
                    return false;
                if (_left is null) {
                    if (node._left is not null)
                        return false;
                } else {
                    if (node._left is null)
                        return false;
                    if (!_left.Equals(node._left))
                        return false;
                }
                if (_right is null) {
                    if (node._right is not null)
                        return false;
                } else {
                    if (node._right is null)
                        return false;
                    if (!_right.Equals(node._right))
                        return false;
                }
                return true;
            }
            return false;
        }

        public override int GetHashCode() {
            var hashcode = Value is null ? 0 : Value.GetHashCode();
            if (_left is not null)
                hashcode = HashCode.Combine(hashcode, _left.GetHashCode());
            if (_right is not null)
                hashcode = HashCode.Combine(hashcode, _right.GetHashCode());
            return hashcode;
        }

        public object Clone() {
            return DeepClone();
        }

        public Node DeepClone() {
            var node = new Node(Value);
            if (_left is not null)
                node.Left = _left.DeepClone();
            if (_right is not null)
                node.Right = _right.DeepClone();
            return node;
        }
    }

    private Node? _root;

    public Node? Root {
        get => _root;
        set {
            if (value is not null && value.Parent is not null) {
                throw new ArgumentException("Node already part of a tree");
            }
            _root = value;
        }
    }

    public Node? Left {
        get => Root?.Left;
        set {
            if (Root is null)
                throw new Exception("No root");
            Root.Left = value;
        }
    }

    public Node? Right {
        get => Root?.Right;
        set {
            if (Root is null)
                throw new Exception("No root");
            Root.Right = value;
        }
    }

    public BinaryTree() : this(null) { }

    public BinaryTree(T value) : this(new Node(value)) { }

    public BinaryTree(Node? root) {
        Root = root;
    }

    public int Count()
        => _root?.Count() ?? 0;

    public IEnumerable<Node> Traverse(TreeTraversal traversal)
        => Root is null ? [] : Root.Traverse(traversal);

    public override string? ToString() {
        StringBuilder sb = new();
        sb.Append("Tree: ");
        Root?.ToString(sb);
        return sb.ToString();
    }

    public override bool Equals(object? obj) {
        if (obj is BinaryTree<T> tree) {
            if (_root is null)
                return tree._root == null;
            if (tree._root is null)
                return false;
            return _root.Equals(tree._root);
        }
        return false;
    }

    public override int GetHashCode() {
        return _root is null ? 0 : _root.GetHashCode();
    }

    public object Clone() {
        var tree = new BinaryTree<T>();
        if (_root is not null) {
            tree.Root = (Node)_root.Clone();
        }
        return tree;
    }
}
