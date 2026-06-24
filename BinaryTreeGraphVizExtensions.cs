using RvB.Graphs;
using System.Text;

namespace RvB.Trees;

public static class BinaryTreeGraphVizExtensions {
    public static bool GenerateImage<T>(this BinaryTree<T> tree, string fileName) {
        var dot = tree.ToDot();
        return GraphViz.GenerateImage(dot, fileName);
    }

    public static bool GenerateImage<T>(this BinaryTree<T>.Node node, string fileName) {
        var dot = node.ToDot();
        return GraphViz.GenerateImage(dot, fileName);
    }

    public static string ToDot<T>(this BinaryTree<T> tree) {
        StringBuilder sb = new();
        sb.AppendLine("digraph graphname {");
        if (tree.Root is not null) {
            var nextSequenceNr = 0;
            tree.Root.ToDot(sb, ref nextSequenceNr);
        }
        sb.AppendLine("}");
        return sb.ToString();
    }

    public static string ToDot<T>(this BinaryTree<T>.Node node) {
        StringBuilder sb = new();
        sb.AppendLine("digraph graphname {");
        var nextSequenceNr = 0;
        node.ToDot(sb, ref nextSequenceNr);
        sb.AppendLine("}");
        return sb.ToString();
    }

    private static void ToDot<T>(this BinaryTree<T>.Node node, StringBuilder sb, ref int nextSequenceNr) {
        var thisSequenceNr = nextSequenceNr;
        var value = $"{node.Value}";
        value = value.Replace("\"", "\\\"");
        sb.AppendLine($"Node{thisSequenceNr} [label=\"{value}\"]");
        if (node.Left is not null) {
            nextSequenceNr += 1;
            sb.AppendLine($"Node{thisSequenceNr} -> Node{nextSequenceNr} [label=\"L\"]");
            node.Left.ToDot(sb, ref nextSequenceNr);
        }
        if (node.Right is not null) {
            nextSequenceNr += 1;
            sb.AppendLine($"Node{thisSequenceNr} -> Node{nextSequenceNr} [label=\"R\"]");
            node.Right.ToDot(sb, ref nextSequenceNr);
        }
    }
}
