using System.Diagnostics.CodeAnalysis;

namespace RvB.Trees;

public sealed class Tree<TNode> where TNode : notnull {
    private readonly TNode _root;
    private readonly Dictionary<TNode, TNode> _child2Parent;
    private readonly Dictionary<TNode, HashSet<TNode>> _parent2Children;

    public TreeNode<TNode> Root { get; }

    public TreeNode<TNode> this[TNode node] {
        get {
            ArgumentNullException.ThrowIfNull(node, nameof(node));
            if (!_parent2Children.ContainsKey(node)) {
                throw new ArgumentException("Node does not exist", nameof(node));
            }
            return new(this, node);
        }
    }

    public Tree(TNode root) {
        ArgumentNullException.ThrowIfNull(root, nameof(root));

        _child2Parent = [];
        _parent2Children = [];

        _root = root;
        Root = new(this, root);
        _parent2Children.Add(root, []);
    }

    public bool AddChild(TNode parent, TNode child) {
        ArgumentNullException.ThrowIfNull(parent, nameof(parent));
        ArgumentNullException.ThrowIfNull(child, nameof(child));

        if (!_parent2Children.TryGetValue(parent, out var children))
            return false;
        if (_child2Parent.ContainsKey(child))
            return false;
        _child2Parent[child] = parent;
        _parent2Children[child] = [];
        return children.Add(child);
    }

    public TreeNode<TNode>? GetParent(TNode node) {
        ArgumentNullException.ThrowIfNull(node, nameof(node));

        if (_child2Parent.TryGetValue(node, out var parent))
            return new(this, parent);
        return null;
    }

    public IEnumerable<TreeNode<TNode>> GetChildNodes(TNode node) {
        ArgumentNullException.ThrowIfNull(node, nameof(node));

        if (_parent2Children.TryGetValue(node, out var children)) {
            foreach (var child in children)
                yield return new(this, child);
        }
    }

    public bool TryGetParent(TNode child, [NotNullWhen(true)] out TreeNode<TNode> parent) {
        ArgumentNullException.ThrowIfNull(child, nameof(child));

        if (_child2Parent.TryGetValue(child, out var parentNode)) {
            parent = new(this, parentNode);
            return true;
        }
        parent = default;
        return false;
    }

    public TreeNode<TNode> GetLeastCommonParent(TNode node1, TNode node2) {
        ArgumentNullException.ThrowIfNull(node1, nameof(node1));
        ArgumentNullException.ThrowIfNull(node2, nameof(node2));
        if (!_parent2Children.ContainsKey(node1)) {
            throw new ArgumentException("Node does not exist", nameof(node1));
        }
        if (!_parent2Children.ContainsKey(node2)) {
            throw new ArgumentException("Node does not exist", nameof(node2));
        }
        var lca = FindLeastCommonAncestor(node1, node2);
        return new(this, lca);
    }

    public bool RemoveSubtree(TNode node) {
        ArgumentNullException.ThrowIfNull(node, nameof(node));

        return RemoveNodes(node);
    }

    public bool RemoveNode(TNode node) {
        ArgumentNullException.ThrowIfNull(node, nameof(node));

        if (_parent2Children.TryGetValue(node, out var children)) {
            var newSiblings = _parent2Children[_child2Parent[node]];
            newSiblings.Remove(node);
            foreach (var child in children) {
                newSiblings.Add(child);
            }
            return _parent2Children.Remove(node);
        }
        return false;
    }

    private TNode FindLeastCommonAncestor(TNode node1, TNode node2) {
        HashSet<TNode> parents = [];
        while (_child2Parent.TryGetValue(node1, out var parent)) {
            parents.Add(node1);
            node1 = parent;
        }
        parents.Add(node1);

        while (_child2Parent.TryGetValue(node2, out var parent)) {
            if (parents.Contains(node2))
                return node2;
            node2 = parent;
        }
        return _root;
    }

    private bool RemoveNodes(TNode parent) {
        if (_parent2Children.TryGetValue(parent, out var children)) {
            foreach (var node in children) {
                _ = RemoveNodes(node);
                _child2Parent.Remove(node);
            }
            return _parent2Children.Remove(parent);
        }
        return false;
    }
}
