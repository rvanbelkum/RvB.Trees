using System.Diagnostics.CodeAnalysis;

namespace RvB.Trees;

public readonly struct TreeNode<TNode> where TNode : notnull {
    public readonly Tree<TNode> Tree { get; }

    internal TreeNode(Tree<TNode> tree, TNode node) {
        Tree = tree;
        Node = node;
    }

    public TNode Node { get; }

    public bool HasParent => Tree?.TryGetParent(Node, out _) ?? false;

    public TreeNode<TNode> Parent {
        get {
            var parent = Tree?.GetParent(Node);
            return parent is null ? throw new Exception("Node does not have a parent") : parent.Value;
        }
    }

    public IEnumerable<TreeNode<TNode>> ChildNodes => Tree?.GetChildNodes(Node) ?? [];

    public bool AddChild(TNode node) => Tree?.AddChild(Node, node) ?? false;


    public override bool Equals([NotNullWhen(true)] object? obj) {
        if (obj is not null && obj is TreeNode<TNode> node)
            return Tree == node.Tree && Node.Equals(node.Node);
        return false;
    }

    public override int GetHashCode() => HashCode.Combine(Tree, Node);

    public override string ToString() => $"{Node}";

    public static implicit operator TNode(TreeNode<TNode> node) => node.Node;

    public static bool operator ==(TreeNode<TNode> left, TreeNode<TNode> right) => left.Equals(right);

    public static bool operator !=(TreeNode<TNode> left, TreeNode<TNode> right) => !(left == right);
}
