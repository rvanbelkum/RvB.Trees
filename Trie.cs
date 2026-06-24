using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

namespace RvB.Trees;

/// <summary>
/// Represents a generic trie (prefix tree) data structure for storing and querying values that implement <see
/// cref="IEnumerable{TKey}"/>.
/// </summary>
/// <remarks>The <see cref="Trie{TKey, TValue}"/> class provides efficient insertion, lookup, and removal of
/// values based on their key sequences. It is particularly useful for scenarios such as prefix-based searching,
/// autocomplete, or dictionary-like structures where keys are sequences of elements.  The trie is case-sensitive and
/// treats each element in the key sequence as a distinct node.</remarks>
/// <typeparam name="TKey">The type of the keys used to traverse the trie. Must be non-nullable.</typeparam>
/// <typeparam name="TValue">The type of the values stored in the trie. Must be a reference type and implement <see cref="IEnumerable{TKey}"/>.</typeparam>
[CollectionBuilder(typeof(TrieCollectionBuilder), nameof(TrieCollectionBuilder.CreateKeyValue))]
public sealed class Trie<TKey, TValue> where TKey : notnull {
    public class Node {
        private static readonly Node[] s_empty = [];

        private TValue? _value = default;
        private Dictionary<TKey, Node>? _childNodes = null;

        public bool IsEntry { get; private set; } = false;

        public TValue? Value => _value;

        internal Node() { }

        public void MarkEntry(TValue value) {
            _value = value;
            IsEntry = true;
        }

        public void ClearEntry() {
            _value = default;
            IsEntry = false;
        }

        public IEnumerable<Node> Children {
            get {
                if (_childNodes is null) {
                    return s_empty;
                }
                return _childNodes.Values;
            }
        }

        public IEnumerable<TKey> Keys {
            get {
                if (_childNodes is null) {
                    return [];
                }
                return _childNodes.Keys;
            }
        }

        public int ChildNodeCount => _childNodes is null ? 0 : _childNodes.Count;

        internal Node GetOrAddChild(TKey c) {
            _childNodes ??= [];
            if (!_childNodes.TryGetValue(c, out var node)) {
                node = new();
                _childNodes.Add(c, node);
            }
            return node;
        }

        internal bool RemoveChild(TKey c) {
            if (_childNodes is null) {
                return false;
            }
            return _childNodes.Remove(c);
        }

        public Node GetChild(TKey c) {
            if (TryGetChild(c, out var node))
                return node;
            throw new ArgumentException($"No such child: {c}", nameof(c));
        }

        public bool TryGetChild(TKey c, [MaybeNullWhen(false)] out Node node) {
            if (_childNodes is null) {
                node = default;
                return false;
            }
            return _childNodes.TryGetValue(c, out node);
        }

        public IEnumerable<TValue> EnumerateValues() {
            if (IsEntry) {
                yield return Value!;
            }
            foreach (var child in Children) {
                foreach (var value in EnumerateValues()) {
                    yield return value;
                }
            }
        }
    }

    private readonly Node _root = new();

    public Node Root => _root;

    /// <summary>
    /// Initializes a new instance of the <see cref="Trie"/> class.
    /// </summary>
    /// <remarks>The <see cref="Trie"/> class represents a data structure used for efficient retrieval of
    /// strings,  commonly used for prefix-based searches or autocomplete functionality.</remarks>
    public Trie() { }

    /// <summary>
    /// Inserts the specified value into the trie at the path defined by the provided keys.
    /// </summary>
    /// <remarks>If the path defined by the keys already exists in the trie, the associated value will be updated.</remarks>
    /// <typeparam name="TKeys">Specifies the type of the keys used to navigate the trie. Must implement IEnumerable<TKey>.</typeparam>
    /// <param name="keys">An enumerable collection of keys representing the path in the trie where the value will be inserted. Cannot be
    /// null.</param>
    /// <param name="value">The value to associate with the specified keys in the trie.</param>
    public void Insert(IEnumerable<TKey> keys, TValue value) {
        var trieNode = _root;
        foreach (TKey c in keys) {
            trieNode = trieNode.GetOrAddChild(c);
        }
        trieNode.MarkEntry(value);
    }

    /// <summary>
    /// Inserts the specified value into the trie at the path defined by the provided keys.
    /// </summary>
    /// <remarks>If the path defined by the keys already exists in the trie, the associated value will be updated.</remarks>
    /// <typeparam name="TKeys">Specifies the type of the keys used to navigate the trie. Must be <see cref="TValue"/> and implement IEnumerable<TKey>.</typeparam>
    /// <remarks>The method traverses the trie using the elements of the provided value. If a node
    /// corresponding to an element does not exist,  it is created. The final node in the traversal is assigned the
    /// specified value.</remarks>
    /// <param name="keys">The value to insert. Each element of the value is used as a key to traverse or create nodes in the trie.</param>
    public void Insert<TKeys>(TKeys keys) where TKeys : IEnumerable<TKey>, TValue {
        var trieNode = _root;
        foreach (TKey c in keys) {
            trieNode = trieNode.GetOrAddChild(c);
        }
        trieNode.MarkEntry(keys);
    }

    public void Insert<TKeys>(IEnumerable<TKeys> values) where TKeys : IEnumerable<TKey>, TValue {
        foreach (var value in values) {
            Insert(value);
        }
    }

    /// <summary>
    /// Searches the trie for all values that match the specified query prefix.
    /// </summary>
    /// <remarks>This method performs a depth-first traversal starting from the node that matches the query
    /// prefix. It yields all values stored in the subtree rooted at that node. If the query prefix does not exist in
    /// the trie, the method terminates without yielding any values.</remarks>
    /// <param name="query">The prefix to search for in the trie. Must not be null.</param>
    /// <returns>An enumerable collection of values associated with nodes that match the specified query prefix. If no matches
    /// are found, the returned collection will be empty.</returns>
    public IEnumerable<TValue> Query(IEnumerable<TKey> query) {
        var trieNode = _root;
        foreach (var c in query) {
            if (!trieNode.TryGetChild(c, out var childNode)) {
                yield break;
            }
            trieNode = childNode;
        }
        var toDo = new Stack<Node>();
        toDo.Push(trieNode);
        while (toDo.TryPop(out trieNode)) {
            if (trieNode.Value is not null) {
                yield return trieNode.Value;
            }
            foreach (var child in trieNode.Children) {
                toDo.Push(child);
            }
        }
    }

    /// <summary>
    /// Determines whether the specified key exists in the collection.
    /// </summary>
    /// <param name="keys">The value to search for in the collection. Cannot be null.</param>
    /// <returns><see langword="true"/> if the specified value exists in the collection; otherwise, <see langword="false"/>.</returns>
    public bool Contains(IEnumerable<TKey> keys)
        => TryGetValue(keys, out _);

    /// <summary>
    /// Attempts to retrieve the value associated with the specified sequence of keys from the trie.
    /// </summary>
    /// <remarks>This method traverses the trie according to the provided keys. If any key does not correspond
    /// to a valid child node, the method returns <see langword="false"/> and sets the output value to its default. If
    /// the traversal is successful and a value exists at the final node, that value is returned.</remarks>
    /// <typeparam name="TKeys">Specifies the type of the key sequence used to traverse the trie. Must implement IEnumerable<TKey>.</typeparam>
    /// <param name="keys">The sequence of keys used to locate the corresponding value in the trie.</param>
    /// <param name="value">When this method returns <see langword="true"/>, contains the value associated with the specified keys;
    /// otherwise, contains the default value for TValue.</param>
    /// <returns><see langword="true"/> if a value is found for the specified keys; otherwise, <see langword="false"/>.</returns>
    public bool TryGetValue(IEnumerable<TKey> keys, [MaybeNullWhen(false)] out TValue value) {
        var trieNode = _root;
        foreach (var c in keys) {
            if (!trieNode.TryGetChild(c, out var childNode)) {
                value = default;
                return false;
            }
            trieNode = childNode;
        }
        if (trieNode.IsEntry) {
            value = trieNode.Value!;
            return true;
        }
        value = default;
        return false;
    }

    public bool TryGetNode(IEnumerable<TKey> value, [MaybeNullWhen(false)] out Node node) {
        var trieNode = _root;
        foreach (var c in value) {
            if (!trieNode.TryGetChild(c, out var childNode)) {
                node = default;
                return false;
            }
            trieNode = childNode;
        }
        node = trieNode;
        return true;
    }

    /// <summary>
    /// Removes the specified value from the trie.
    /// </summary>
    /// <remarks>The method traverses the trie to locate the specified value and removes it if found. If the
    /// value is not present, the method returns <see langword="false"/> without making any changes.</remarks>
    /// <param name="value">The value to remove from the trie. Cannot be <see langword="null"/>.</param>
    /// <returns><see langword="true"/> if the value was successfully removed; otherwise, <see langword="false"/> if the value
    /// was not found in the trie.</returns>
    public bool Remove(IEnumerable<TKey> value) {
        var trieNode = _root;
        var keys = value.ToArray();
        var parents = new Stack<Node>();
        foreach (var c in keys) {
            if (!trieNode.TryGetChild(c, out var childNode))
                return false;
            parents.Push(trieNode);
            trieNode = childNode;
        }
        if (!trieNode.IsEntry) {
            return false;
        }
        trieNode.ClearEntry();
        var index = keys.Length - 1;
        while (!trieNode.IsEntry && trieNode.ChildNodeCount == 0 && parents.TryPop(out var parent)) {
            parent.RemoveChild(keys[index--]);
            trieNode = parent;
        }
        return true;
    }

    public IEnumerator<TValue> GetEnumerator() {
        throw new NotImplementedException();
    }
}


[CollectionBuilder(typeof(TrieCollectionBuilder), nameof(TrieCollectionBuilder.CreateKey))]
public sealed class Trie<TKey> where TKey : notnull {
    public class Node {
        private static readonly Node[] s_empty = [];

        private TKey[]? _value;
        private Dictionary<TKey, Node>? _childNodes = null;

        public bool IsEntry { get; private set; } = false;

        public TKey[]? Value => _value;

        internal Node() { }

        public void MarkEntry(TKey[] value) {
            _value = value;
            IsEntry = true;
        }

        public void ClearEntry() {
            _value = null;
            IsEntry = false;
        }

        public IEnumerable<Node> Children {
            get {
                if (_childNodes is null) {
                    return s_empty;
                }
                return _childNodes.Values;
            }
        }

        public IEnumerable<TKey> Keys {
            get {
                if (_childNodes is null) {
                    return [];
                }
                return _childNodes.Keys;
            }
        }

        public int ChildNodeCount => _childNodes is null ? 0 : _childNodes.Count;

        internal Node GetOrAddChild(TKey c) {
            _childNodes ??= [];
            if (!_childNodes.TryGetValue(c, out var node)) {
                node = new();
                _childNodes.Add(c, node);
            }
            return node;
        }

        internal bool RemoveChild(TKey c) {
            if (_childNodes is null) {
                return false;
            }
            return _childNodes.Remove(c);
        }

        public Node GetChild(TKey c) {
            if (TryGetChild(c, out var node))
                return node;
            throw new ArgumentException($"No such child: {c}", nameof(c));
        }

        public bool TryGetChild(TKey c, [MaybeNullWhen(false)] out Node node) {
            if (_childNodes is null) {
                node = default;
                return false;
            }
            return _childNodes.TryGetValue(c, out node);
        }

        public IEnumerable<TKey[]?> EnumerateValues() {
            if (IsEntry) {
                yield return Value;
            }
            foreach (var child in Children) {
                foreach (var value in EnumerateValues()) {
                    yield return value;
                }
            }
        }
    }

    private readonly Node _root = new();

    public Node Root => _root;

    /// <summary>
    /// Initializes a new instance of the <see cref="Trie"/> class.
    /// </summary>
    /// <remarks>The <see cref="Trie"/> class represents a data structure used for efficient retrieval of
    /// strings,  commonly used for prefix-based searches or autocomplete functionality.</remarks>
    public Trie() { }

    public Trie(IEnumerable<IEnumerable<TKey>> values) {
        foreach (var v in values)
            Insert(v);
    }

    /// <summary>
    /// Inserts the specified value into the trie.
    /// </summary>
    /// <remarks>The method traverses the trie using the elements of the provided value. If a node
    /// corresponding to an element does not exist,  it is created. The final node in the traversal is assigned the
    /// specified value.</remarks>
    /// <param name="value">The value to insert. Each element of the value is used as a key to traverse or create nodes in the trie.</param>
    public void Insert(IEnumerable<TKey> value) {
        var trieNode = _root;
        foreach (TKey c in value) {
            trieNode = trieNode.GetOrAddChild(c);
        }
        trieNode.MarkEntry([.. value]);
    }

    public void Insert(IEnumerable<IEnumerable<TKey>> values) {
        foreach (var value in values) {
            Insert(value);
        }
    }

    /// <summary>
    /// Searches the trie for all values that match the specified query prefix.
    /// </summary>
    /// <remarks>This method performs a depth-first traversal starting from the node that matches the query
    /// prefix. It yields all values stored in the subtree rooted at that node. If the query prefix does not exist in
    /// the trie, the method terminates without yielding any values.</remarks>
    /// <param name="query">The prefix to search for in the trie. Must not be null.</param>
    /// <returns>An enumerable collection of values associated with nodes that match the specified query prefix. If no matches
    /// are found, the returned collection will be empty.</returns>
    public IEnumerable<TKey[]> Query(IEnumerable<TKey> query) {
        var trieNode = _root;
        foreach (var c in query) {
            if (!trieNode.TryGetChild(c, out var childNode)) {
                yield break;
            }
            trieNode = childNode;
        }
        var toDo = new Stack<Node>();
        toDo.Push(trieNode);
        while (toDo.TryPop(out trieNode)) {
            if (trieNode.IsEntry) {
                yield return trieNode.Value!;
            }
            foreach (var child in trieNode.Children) {
                toDo.Push(child);
            }
        }
    }

    /// <summary>
    /// Determines whether the specified value exists in the collection.
    /// </summary>
    /// <param name="value">The value to search for in the collection. Cannot be null.</param>
    /// <returns><see langword="true"/> if the specified value exists in the collection; otherwise, <see langword="false"/>.</returns>
    public bool Contains(IEnumerable<TKey> value) {
        var trieNode = _root;
        foreach (var c in value) {
            if (!trieNode.TryGetChild(c, out var childNode)) {
                return false;
            }
            trieNode = childNode;
        }
        return trieNode.IsEntry;
    }

    public bool TryGetValue(IEnumerable<TKey> keys, [MaybeNullWhen(false)] out TKey[] value) {
        var trieNode = _root;
        foreach (var c in keys) {
            if (!trieNode.TryGetChild(c, out var childNode)) {
                value = default;
                return false;
            }
            trieNode = childNode;
        }
        if (trieNode.IsEntry) {
            value = trieNode.Value!;
            return true;
        }
        value = default;
        return false;
    }

    public bool TryGetNode(IEnumerable<TKey> value, [MaybeNullWhen(false)] out Node node) {
        var trieNode = _root;
        foreach (var c in value) {
            if (!trieNode.TryGetChild(c, out var childNode)) {
                node = default;
                return false;
            }
            trieNode = childNode;
        }
        node = trieNode;
        return true;
    }

    /// <summary>
    /// Removes the specified value from the trie.
    /// </summary>
    /// <remarks>The method traverses the trie to locate the specified value and removes it if found. If the
    /// value is not present, the method returns <see langword="false"/> without making any changes.</remarks>
    /// <param name="value">The value to remove from the trie. Cannot be <see langword="null"/>.</param>
    /// <returns><see langword="true"/> if the value was successfully removed; otherwise, <see langword="false"/> if the value
    /// was not found in the trie.</returns>
    public bool Remove(IEnumerable<TKey> value) {
        var trieNode = _root;
        var keys = value.ToArray();
        var parents = new Stack<Node>();
        foreach (var c in keys) {
            if (!trieNode.TryGetChild(c, out var childNode))
                return false;
            parents.Push(trieNode);
            trieNode = childNode;
        }
        if (!trieNode.IsEntry) {
            return false;
        }
        trieNode.ClearEntry();
        var index = keys.Length - 1;
        while (!trieNode.IsEntry && trieNode.ChildNodeCount == 0 && parents.TryPop(out var parent)) {
            parent.RemoveChild(keys[index--]);
            trieNode = parent;
        }
        return true;
    }

    public IEnumerator<IEnumerable<TKey>> GetEnumerator() {
        throw new NotImplementedException();
    }
}

public static class TrieCollectionBuilder {
    public static Trie<TKey, TValue> CreateKeyValue<TKey, TValue>(ReadOnlySpan<TValue> items) where TKey : notnull where TValue : IEnumerable<TKey> {
        var trie = new Trie<TKey, TValue>();
        foreach (var item in items) {
            trie.Insert(item);
        }
        return trie;
    }

    public static Trie<TKey> CreateKey<TKey>(ReadOnlySpan<IEnumerable<TKey>> items) where TKey : notnull {
        var trie = new Trie<TKey>();
        foreach (var item in items) {
            trie.Insert(item);
        }
        return trie;
    }
}
