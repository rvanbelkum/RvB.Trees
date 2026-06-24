using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace RvB.Trees;

/// <summary>
/// Represents a mutable binary tree structure where nodes are stored in a contiguous array, enabling efficient access
/// and manipulation of tree nodes by index.
/// </summary>
/// <remarks>This implementation provides a binary tree with value semantics for nodes and supports efficient
/// subtree operations, such as copying and detaching. The tree is designed for scenarios where frequent structural
/// modifications and fast traversal are required. Nodes are managed internally using indices and versioning to ensure
/// validity and detect deleted or invalid nodes. The tree supports initialization from a single value or a nested node
/// structure, and exposes the root node for direct manipulation. Thread safety is not guaranteed; external
/// synchronization is required for concurrent access.</remarks>
/// <typeparam name="T">The type of values stored in the tree nodes.</typeparam>
public sealed class BinaryTreeArray<T> {
    private const uint MinInvalidIndex = 0x80000000;
    private const uint NoIndex = uint.MaxValue;
    private const uint NoRootIndex = uint.MaxValue - 1;
    private const uint DeletedParentIndex = uint.MaxValue - 2;
    private const int DefaultSize = 32;

    private struct Element {
        public uint Version;
        public uint Parent;
        public uint Left;
        public uint Right;
        public T Value;

        public void Init(T value) {
            Version += 1;
            Parent = Left = Right = NoIndex;
            Value = value;
        }

        public void MarkAsDeleted(uint nextDeletedIndex) {
            Version += 1;
            Parent = DeletedParentIndex;
            Left = Right = nextDeletedIndex;
        }

        public override readonly string ToString() {
            var s = string.Empty;
            if (Parent == 0 && Left == 0 && Right == 0)
                return s;
            if (Parent == NoIndex) {
                s += "Top";
            } else if (Parent == DeletedParentIndex) {
                s += "Deleted";
            } else {
                s += $"P={Parent}";
            }
            if (Left != NoIndex) {
                s += $", L={Left}";
            }
            if (Right != NoIndex) {
                s += $", R={Right}";
            }
            s += $", \"{Value}\" (v{Version})";
            return s;
        }
    }

    private Element[] _elements;
    private uint _nextFreeIndex;
    private uint _firstDeletedIndex;
    private Node _rootNode;

    /// <summary>
    /// Represents a new node to be used when initializing a <see cref="BinaryTreeArray{T}"/> instance.
    /// It holds a value and references to left and right child nodes.
    /// </summary>
    /// <remarks>This class is typically used to build <see cref="BinaryTreeArray{T}"/> trees.
    /// The node is immutable after initialization, except for its child references, which can be set during object
    /// construction using object initializers.</remarks>
    public class NewNode {
        private readonly T _value;

        private NewNode? _left;

        private NewNode? _right;

        public T Value => _value;

        public NewNode? Left {
            get => _left;
            init { _left = value; }
        }

        public NewNode? Right {
            get => _right;
            init { _right = value; }
        }

        public NewNode() {
            _value = default!;
        }

        public NewNode(T value) {
            _value = value;
        }
    }

    /// <summary>
    /// Represents a node within a binary tree structure managed by a <see cref="BinaryTreeArray{T}"/> instance. Provides access to
    /// the node's value, relationships to parent and child nodes, and supports operations for modifying or removing
    /// nodes within the tree.
    /// </summary>
    /// <remarks>A Node instance acts as a view of a specific element in the underlying tree. Nodes are
    /// value types and are typically obtained from the <see cref="BinaryTreeArray{T}"/> or <see cref="BinaryTreeArray{T}.Node"/> API.
    /// Modifying a node or its children may affect the structure of the tree. The Node struct is immutable with respect to its identity,
    /// but the value and child relationships it references can be updated through provided methods. Thread safety is not guaranteed;
    /// concurrent modifications to the tree or its nodes should be externally synchronized.</remarks>
    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    public readonly struct Node {
        private enum ChildType : byte {
            Left,
            Right,
        }

        private readonly BinaryTreeArray<T> _tree;
        private readonly uint _index;
        private readonly uint _version;
        // Only used when _index refers to the parent in a Null node (MinInvalidIndex <= _index < DeletedParentIndex).
        private readonly ChildType _childType;

        private Node(BinaryTreeArray<T> tree, uint parentIndex, uint version, ChildType childType) {
            _tree = tree;
            _index = parentIndex | MinInvalidIndex;
            _version = version;
            _childType = childType;
        }

        internal Node(BinaryTreeArray<T> tree, uint index, uint version) {
            _tree = tree;
            _index = index;
            _version = version;
        }

        internal BinaryTreeArray<T> Tree => _tree;

        internal uint Index => _index;

        internal uint Version => _version;

        #region Public API
        public bool IsNull => _index >= MinInvalidIndex;

        public T Value {
            get => GetThisElement().Value;
            set {
                ref var element = ref GetThisElement();
                element.Value = value;
            }
        }

        public bool IsRoot {
            get {
                var rootNode = _tree._rootNode;
                return rootNode.Index != NoIndex && _index == rootNode.Index;
            }
        }

        public bool IsLeaf {
            get {
                var element = GetThisElement();
                return element.Left >= MinInvalidIndex && element.Right >= MinInvalidIndex;
            }
        }

        public Node Parent => GetParentNode();

        public Node Left => GetChildNode(ChildType.Left);

        public bool HasLeft {
            get {
                var element = GetThisElement();
                return element.Left < MinInvalidIndex;
            }
        }

        public Node Right => GetChildNode(ChildType.Right);

        public bool HasRight {
            get {
                var element = GetThisElement();
                return element.Right < MinInvalidIndex;
            }
        }

        public Node CopyFrom(Node node) {
            var sourceElement = node.GetThisElement();
            var sourceTree = node._tree;
            if (IsRoot) {
                ref var element = ref _tree.AllocateElement(sourceElement.Value, out var index);
                _tree._rootNode = new Node(_tree, index, element.Version);
                if (sourceElement.Left < MinInvalidIndex) {
                    ref var childElement = ref CopyUnchecked(index, ref element.Left, sourceTree, sourceElement.Left, out var childIndex);
                    element.Left = childIndex;
                }
                if (sourceElement.Right < MinInvalidIndex) {
                    ref var childElement = ref CopyUnchecked(index, ref element.Right, sourceTree, sourceElement.Right, out var childIndex);
                    element.Right = childIndex;
                }
                return _tree._rootNode;
            }
            ref var parentElement = ref GetParentElement(out uint parentIndex, out var childType);
            var sourceIndex = node._index;

            if (childType == ChildType.Left) {
                var oldChildIndex = parentElement.Left;
                ref var element = ref CopyUnchecked(parentIndex, ref parentElement.Left, sourceTree, sourceIndex, out var index);
                if (oldChildIndex < MinInvalidIndex) {
                    ref var oldChildElement = ref GetElement(oldChildIndex);
                    oldChildElement.Parent = NoIndex;
                }
                return new(_tree, index, element.Version);
            } else {
                var oldChildIndex = parentElement.Right;
                ref var element = ref CopyUnchecked(parentIndex, ref parentElement.Right, sourceTree, sourceIndex, out var index);
                if (oldChildIndex < MinInvalidIndex) {
                    ref var oldChildElement = ref GetElement(oldChildIndex);
                    oldChildElement.Parent = NoIndex;
                }
                return new(_tree, index, element.Version);
            }
        }

        public Node Set(T value)
            => Set(value, out _);

        public Node Set(T value, out Node previousNode) {
            previousNode = this;
            if (IsRoot) {
                Detach();
                ref var rootElement = ref _tree.AllocateElement(value, out var rootIndex);
                _tree._rootNode = new(_tree, rootIndex, rootElement.Version);
                return _tree._rootNode;
            }
            ref var parentElement = ref GetParentElement(out var parentIndex, out var childType);
            if (childType == ChildType.Left) {
                return SetChild(parentIndex, ref parentElement.Left, value);
            } else {
                return SetChild(parentIndex, ref parentElement.Right, value);
            }
        }

        public Node Set(NewNode newNode)
            => Set(newNode, out _);

        public Node Set(NewNode newNode, out Node previousNode) {
            previousNode = this;
            if (IsRoot) {
                Detach();
                ref var rootElement = ref _tree.AllocateElement(newNode.Value, out var rootIndex);
                _tree._rootNode = new(_tree, rootIndex, rootElement.Version);
                if (newNode.Left != null) {
                    AddNewNodesUnchecked(rootIndex, ref rootElement.Left, newNode.Left, out var _);
                }
                if (newNode.Right != null) {
                    AddNewNodesUnchecked(rootIndex, ref rootElement.Right, newNode.Right, out var _);
                }
                return _tree._rootNode;
            }
            ref var parentElement = ref GetParentElement(out var parentIndex, out var childType);
            if (childType == ChildType.Left) {
                return SetChild(parentIndex, ref parentElement.Left, newNode);
            } else {
                return SetChild(parentIndex, ref parentElement.Right, newNode);
            }
        }

        public Node Set(Node childNode)
            => Set(childNode, out _);

        public Node Set(Node childNode, out Node previousNode) {
            ExceptionHelper.ThrowIfDifferentTrees(_tree, childNode._tree);
            previousNode = this;
            var childElement = childNode.GetThisElement();
            if (IsRoot) {
                Detach();
                ref var rootElement = ref _tree.AllocateElement(childElement.Value, out var rootIndex);
                _tree._rootNode = new(_tree, rootIndex, rootElement.Version);
                if (childElement.Left < MinInvalidIndex) {
                    SetChildUnchecked(rootIndex, ref rootElement.Left, childElement.Left);
                }
                if (childElement.Right < MinInvalidIndex) {
                    SetChildUnchecked(rootIndex, ref rootElement.Right, childElement.Right);
                }
                return _tree._rootNode;
            }
            ref var parentElement = ref GetParentElement(out var parentIndex, out var childType);
            var childIndex = childNode._index;
            if (childType == ChildType.Left) {
                SetChildUnchecked(parentIndex, ref parentElement.Left, childIndex);
            } else {
                SetChildUnchecked(parentIndex, ref parentElement.Right, childIndex);
            }
            return childNode;
        }

        public void Delete() {
            if (_index < MinInvalidIndex) {
                Detach();
                DeleteUnchecked(_index);
            }
        }

        public Node Detach() {
            if (_index < MinInvalidIndex) {
                Validate();
                DetachUnchecked(_index);
                if (IsRoot) {
                    _tree._rootNode = new(_tree, NoRootIndex, 0);
                }
            }
            return this;
        }

        public void Traverse(TreeTraversal traversal, Action<Node> action) {
            var traverser = traversal switch {
                TreeTraversal.DepthFirstPreOrder => TraversePreOrder(),
                TreeTraversal.DepthFirstInOrder => TraverseInOrder(),
                TreeTraversal.DepthFirstPostOrder => TraversePostOrder(),
                TreeTraversal.BreadthFirst => TraverseBreadthFirst(),
                _ => throw new NotImplementedException()
            };
            foreach (var node in traverser)
                action(node);
        }

        public IEnumerable<Node> Traverse(TreeTraversal traversal) {
            return traversal switch {
                TreeTraversal.DepthFirstPreOrder => TraversePreOrder(),
                TreeTraversal.DepthFirstInOrder => TraverseInOrder(),
                TreeTraversal.DepthFirstPostOrder => TraversePostOrder(),
                TreeTraversal.BreadthFirst => TraverseBreadthFirst(),
                _ => throw new NotImplementedException()
            };
        }

        public IEnumerable<Node> TraverseInOrder() {
            if (IsNull)
                yield break;
            var stack = new Stack<Node>();
            var curr = this;
            do {
                while (!curr.IsNull) {
                    stack.Push(curr);
                    curr = curr.Left;
                }
                curr = stack.Pop();
                yield return curr;
                curr = curr.Right;
            } while (!curr.IsNull || stack.Count > 0);
        }

        public IEnumerable<Node> TraversePreOrder() {
            if (IsNull)
                yield break;
            var stack = new Stack<Node>();
            stack.Push(this);
            while (stack.TryPop(out var node)) {
                yield return node;
                if (node.HasRight)
                    stack.Push(node.Right);
                if (node.HasLeft)
                    stack.Push(node.Left);
            }
        }

        public IEnumerable<Node> TraversePostOrder() {
            if (IsNull)
                yield break;
            var stack1 = new Stack<Node>();
            var stack2 = new Stack<Node>();

            stack1.Push(this);
            while (stack1.TryPop(out var node)) {
                stack2.Push(node);
                if (node.HasLeft) {
                    stack1.Push(node.Left);
                }
                if (node.HasRight) {
                    stack1.Push(node.Right);
                }
            }
            while (stack2.TryPop(out var node)) {
                yield return node;
            }
        }

        public IEnumerable<Node> TraverseBreadthFirst() {
            if (IsNull)
                yield break;
            var queue = new Queue<Node>();
            queue.Enqueue(this);
            while (queue.TryDequeue(out var node)) {
                yield return node;
                if (node.HasLeft)
                    queue.Enqueue(node.Left);
                if (node.HasRight)
                    queue.Enqueue(node.Right);
            }
        }

        public override string ToString()
            => IsNull ? "(null)" : $"{Value}";

        public override bool Equals([NotNullWhen(true)] object? obj)
            => obj is Node node && node._tree == _tree && node._index == _index && node._version == _version && node._childType == _childType;

        public override int GetHashCode()
            => HashCode.Combine(_tree, _index, _version, _childType);

        public static bool operator ==(Node left, Node right)
            => left.Equals(right);

        public static bool operator !=(Node left, Node right)
            => !left.Equals(right);
        #endregion

        #region Private Methods
        private void Validate() {
            _ = GetElementWithVersionCheck(_index, _version);
        }

        private ref Element GetThisElement() {
            return ref GetElementWithVersionCheck(_index, _version);
        }

        private ref Element GetElementWithVersionCheck(uint index, uint version) {
            ref var element = ref GetElement(index);
            if (element.Version != version)
                ExceptionHelper.ThrowVersionMismatch();
            return ref element;
        }

        private ref Element GetElement(uint index) {
            ExceptionHelper.ThrowIfNoTree(_tree);
            if (index >= _tree._nextFreeIndex) {
                ExceptionHelper.ThrowInvalidIndex();
            }
            ref var element = ref _tree._elements[index];
            if (element.Parent == DeletedParentIndex) {
                ExceptionHelper.ThrowDeletedNode();
            }
            return ref element;
        }

        private ref Element GetParentElement(out uint parentIndex, out ChildType childType) {
            if (_index >= MinInvalidIndex) {
                parentIndex = _index & ~MinInvalidIndex;
                childType = _childType;
                return ref GetElementWithVersionCheck(parentIndex, _version);
            } else {
                ref var element = ref GetThisElement();
                parentIndex = element.Parent;
                ref var parentElement = ref GetElement(parentIndex);
                childType = parentElement.Left == _index ? ChildType.Left : ChildType.Right;
                return ref parentElement;
            }
        }

        private Node GetParentNode() {
            var element = GetThisElement();
            var parentIndex = element.Parent;
            if (parentIndex >= MinInvalidIndex)
                return new(_tree, NoIndex, 0u);
            var relatedElement = _tree._elements[parentIndex];
            return new(_tree, parentIndex, relatedElement.Version);
        }

        private Node GetChildNode(ChildType nodeType) {
            var element = GetThisElement();
            var relatedIndex = nodeType switch {
                ChildType.Left => element.Left,
                ChildType.Right => element.Right,
                _ => throw new NotSupportedException()
            };
            if (relatedIndex >= MinInvalidIndex)
                return new(_tree, _index, _version, nodeType);
            var relatedElement = _tree._elements[relatedIndex];
            return new(_tree, relatedIndex, relatedElement.Version);
        }

        private Node SetChild(uint parentIndex, ref uint childReference, T value) {
            if (childReference < MinInvalidIndex) {
                DetachUnchecked(childReference);
            }
            ref var childElement = ref _tree.AllocateElement(value, out var index);
            childReference = index;
            childElement.Parent = parentIndex;
            return new(_tree, index, childElement.Version);
        }

        private Node SetChild(uint parentIndex, ref uint childReference, NewNode newNode) {
            if (childReference < MinInvalidIndex) {
                DetachUnchecked(childReference);
            }
            ref var childElement = ref AddNewNodesUnchecked(parentIndex, ref childReference, newNode, out var childIndex);
            return new(_tree, childIndex, childElement.Version);
        }

        #region Unchecked Methods: calling function is responsible for providing validated input.
        private void DetachUnchecked(uint childIndex) {
            Debug.Assert(childIndex <= _tree._nextFreeIndex);
            ref var childElement = ref _tree._elements[childIndex];
            DetachUnchecked(childIndex, ref childElement.Parent);
        }

        private void DetachUnchecked(uint childIndex, ref uint parentReference) {
            if (parentReference < MinInvalidIndex) {
                Debug.Assert(parentReference <= _tree._nextFreeIndex);
                Debug.Assert(childIndex <= _tree._nextFreeIndex);
                ref var parentElement = ref _tree._elements[parentReference];
                if (parentElement.Left == childIndex) {
                    parentElement.Left = NoIndex;
                } else {
                    Debug.Assert(parentElement.Right == childIndex);
                    parentElement.Right = NoIndex;
                }
                parentReference = NoIndex;
            }
        }

        private void SetChildUnchecked(uint parentIndex, ref uint childReference, uint childIndex) {
            if (childReference < MinInvalidIndex) {
                DetachUnchecked(childReference);
            }
            var childElement = _tree._elements[childIndex];
            if (childElement.Parent < MinInvalidIndex) {
                DetachUnchecked(childIndex, ref childElement.Parent);
            }
            childReference = childIndex;
            childElement.Parent = parentIndex;
        }

        private void AddNewChildUnchecked(uint parentIndex, NewNode child, bool left) {
            Debug.Assert(parentIndex <= _tree._nextFreeIndex);
            ref var element = ref GetElement(parentIndex);
            ref var childElement = ref _tree.AllocateElement(child.Value, out var childIndex);
            if (left) {
                element.Left = childIndex;
            } else {
                element.Right = childIndex;
            }
            childElement.Parent = parentIndex;
            if (child.Left != null) {
                AddNewChildUnchecked(childIndex, child.Left, left: true);
            }
            if (child.Right != null) {
                AddNewChildUnchecked(childIndex, child.Right, left: false);
            }
        }

        private ref Element CopyUnchecked(uint parentIndex, ref uint childReference, BinaryTreeArray<T> sourceTree, uint sourceIndex, out uint index) {
            var allocateElement = _tree.AllocateElement;
            return ref CopyRecursive(parentIndex, ref childReference, sourceIndex, out index);

            ref Element CopyRecursive(uint parentIndex, ref uint childReference, uint sourceIndex, out uint index) {
                var sourceElement = sourceTree._elements[sourceIndex];
                ref var element = ref allocateElement(sourceElement.Value, out index);
                if (sourceElement.Left < MinInvalidIndex) {
                    CopyRecursive(index, ref element.Left, sourceElement.Left, out _);
                }
                if (sourceElement.Right < MinInvalidIndex) {
                    CopyRecursive(index, ref element.Right, sourceElement.Right, out _);
                }
                childReference = index;
                element.Parent = parentIndex;
                return ref element;
            }
        }

        private ref Element AddNewNodesUnchecked(uint parentIndex, ref uint childReference, NewNode newNode, out uint childIndex) {
            var allocateElement = _tree.AllocateElement;
            Debug.Assert(parentIndex <= _tree._nextFreeIndex);
            return ref AddNewNodesRecursive(parentIndex, ref childReference, newNode, out childIndex);

            ref Element AddNewNodesRecursive(uint parentIndex, ref uint childReference, NewNode newNode, out uint childIndex) {
                ref var child = ref allocateElement(newNode.Value, out childIndex);
                childReference = childIndex;
                child.Parent = parentIndex;
                if (newNode.Left != null) {
                    AddNewNodesRecursive(childIndex, ref child.Left, newNode.Left, out _);
                }
                if (newNode.Right != null) {
                    AddNewNodesRecursive(childIndex, ref child.Right, newNode.Right, out _);
                }
                return ref child;
            }
        }

        private void DeleteUnchecked(uint index) {
            var tree = _tree;
            Debug.Assert(index <= tree._nextFreeIndex);
            DeleteRecursive(index);

            void DeleteRecursive(uint index) {
                ref var element = ref tree._elements[index];
                if (element.Left < MinInvalidIndex)
                    DeleteRecursive(element.Left);
                if (element.Right < MinInvalidIndex)
                    DeleteRecursive(element.Right);
                element.MarkAsDeleted(tree._firstDeletedIndex);
                tree._firstDeletedIndex = index;
            }
        }
        #endregion

        #endregion
    }

    public Node Root {
        get => _rootNode;
        set {
            if (_rootNode.IsNull && value.IsNull)
                return;
            ExceptionHelper.ThrowIfDifferentTrees(this, value.Tree);
            if (!value.IsNull) {
                value.Detach();
            }
            _rootNode = value;
        }
    }

    public NewNode Left {
        init {
            ExceptionHelper.ThrowIfNoRoot(this);
            _rootNode.Left.Set(value);
        }
    }

    public NewNode Right {
        init {
            ExceptionHelper.ThrowIfNoRoot(this);
            _rootNode.Right.Set(value);
        }
    }

    public BinaryTreeArray(int requestedSize) {
        ArgumentOutOfRangeException.ThrowIfNegative(requestedSize);
        var size = BitOperations.RoundUpToPowerOf2((uint)requestedSize);
        if (size == 0 || size > Array.MaxLength) {
            size = (uint)requestedSize;
        }
        _elements = new Element[size];
        Array.Fill(_elements, default);
        _rootNode = new(this, NoRootIndex, 0);
        _firstDeletedIndex = NoIndex;
    }

    public BinaryTreeArray() : this(DefaultSize) { }

    public BinaryTreeArray(T value) : this(DefaultSize) {
        ref var rootElement = ref AllocateElement(value, out var index);
        _rootNode = new(this, index, rootElement.Version);
    }

    public BinaryTreeArray(BinaryTreeArray<T> tree) {
        if (tree.Root.IsNull) {
            _elements = new Element[DefaultSize];
            _rootNode = new(this, NoIndex, 0);
            _firstDeletedIndex = NoIndex;
            return;
        }
        var elementCount = tree._nextFreeIndex;
        var size = BitOperations.RoundUpToPowerOf2(elementCount);
        if (size == 0 || size > Array.MaxLength) {
            size = elementCount;
        }
        _elements = new Element[size];
        tree._elements.AsSpan(0, (int)elementCount).CopyTo(_elements);
        _nextFreeIndex = tree._nextFreeIndex;
        _firstDeletedIndex = tree._firstDeletedIndex;
        _rootNode = new(this, tree._rootNode.Index, tree._rootNode.Version);
    }

    public BinaryTreeArray(NewNode newNode) : this() {
        ref var rootElement = ref AllocateElement(newNode.Value, out var index);
        _rootNode = new(this, index, rootElement.Version);
        if (newNode.Left != null) {
            _rootNode.Left.Set(newNode.Left);
        }
        if (newNode.Right != null) {
            _rootNode.Right.Set(newNode.Right);
        }
    }

    public IEnumerable<Node> Traverse(TreeTraversal traversal) {
        return traversal switch {
            TreeTraversal.DepthFirstPreOrder => _rootNode.TraversePreOrder(),
            TreeTraversal.DepthFirstInOrder => _rootNode.TraverseInOrder(),
            TreeTraversal.DepthFirstPostOrder => _rootNode.TraversePostOrder(),
            TreeTraversal.BreadthFirst => _rootNode.TraverseBreadthFirst(),
            _ => throw new NotImplementedException()
        };
    }

    public IEnumerable<Node> DanglingNodes() {
        var rootIndex = _rootNode.Index;
        for (uint index = 0; index < _nextFreeIndex; index += 1) {
            if (index != rootIndex && _elements[index].Parent == NoIndex) {
                yield return new Node(this, index, _elements[index].Version);
            }
        }
    }

    public void DeleteDanglingNodes() {
        var rootIndex = _rootNode.Index;
        for (uint index = 0; index < _nextFreeIndex; index += 1) {
            if (index != rootIndex && _elements[index].Parent == NoIndex) {
                var node = new Node(this, index, _elements[index].Version);
                node.Delete();
            }
        }
    }

    private ref Element AllocateElement(T value, out uint index) {
        var elements = _elements;
        if (_firstDeletedIndex < MinInvalidIndex) {
            // Reuse a deleted element
            index = _firstDeletedIndex;
            ref var element = ref _elements[index];
            _firstDeletedIndex = element.Left;
            element.Init(value);
            return ref element;
        } else {
            index = _nextFreeIndex++;
            if (index == elements.Length) {
                var newLength = elements.Length << 1;
                Array.Resize(ref elements, newLength);
                _elements = elements;
            }
            ref var element = ref elements[index];
            element.Init(value);
            return ref element;
        }
    }

    private static class ExceptionHelper {
        [DoesNotReturn]
        public static void ThrowInvalidIndex() => throw new Exception("Invalid node: index out of range");

        [DoesNotReturn]
        public static void ThrowVersionMismatch() => throw new Exception("Invalid node: it might have been deleted");

        [DoesNotReturn]
        public static void ThrowNoTree() => throw new Exception("Invalid node: it does not belong to any Tree");

        [DoesNotReturn]
        public static void ThrowDifferentTrees() => throw new Exception("Invalid node: it is not part of this Tree");

        [DoesNotReturn]
        public static void ThrowDeletedNode() => throw new Exception("Node has been deleted");

        public static void ThrowIfNoRoot(BinaryTreeArray<T> tree) {
            if (tree.Root.IsNull) {
                throw new Exception("Tree does not have a root node");
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void ThrowIfNoTree(BinaryTreeArray<T>? tree) {
            if (tree == null) {
                ThrowNoTree();
            }
        }

        public static void ThrowIfDifferentTrees(BinaryTreeArray<T> tree, BinaryTreeArray<T> tree2) {
            if (tree != tree2) {
                ThrowDifferentTrees();
            }
        }
    }
}
