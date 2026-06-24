using System.Collections;
using System.Diagnostics.CodeAnalysis;

namespace RvB.Trees;

/// <summary>
/// Generic B-Tree with custom comparer and support for duplicate keys.
/// </summary>
public class BTree2<TKey, TValue> : IEnumerable<KeyValuePair<TKey, TValue>> {
    private readonly int _degree;
    private readonly IComparer<TKey> _comparer;
    private Node _root;

    public int Count { get; private set; }

    public BTree2(int minimumDegree = 2, IComparer<TKey>? comparer = null) {
        if (minimumDegree < 2)
            throw new ArgumentOutOfRangeException(nameof(minimumDegree), "Minimum degree must be >= 2.");

        _degree = minimumDegree;
        _comparer = comparer ?? Comparer<TKey>.Default;
        _root = new Node(_degree, leaf: true, _comparer);
    }

    #region Public API

    public void Insert(TKey key, TValue value) {
        if (_root.KeyCount == 2 * _degree - 1) {
            var s = new Node(_degree, leaf: false, _comparer);
            s.Children[0] = _root;
            s.SplitChild(0);
            _root = s;
        }
        _root.InsertNonFull(key, value);
        Count++;
    }

    public bool TryGetValue(TKey key, [MaybeNullWhen(false)] out TValue value) {
        return _root.TryFind(key, out value);
    }

    /// <summary>
    /// Returns all values associated with a given key (for duplicates).
    /// </summary>
    public IEnumerable<TValue> GetAll(TKey key) {
        var results = new List<TValue>();
        _root.CollectAll(key, results);
        return results;
    }

    public bool Remove(TKey key) {
        bool removed = _root.Delete(key);
        if (removed) {
            Count--;
            if (_root.KeyCount == 0 && !_root.IsLeaf) {
                _root = _root.Children[0];
            }
        }
        return removed;
    }

    public void Traverse(Action<TKey, TValue> action) => _root.Traverse(action);

    public IEnumerator<KeyValuePair<TKey, TValue>> GetEnumerator() {
        var stack = new Stack<(Node, int)>();
        stack.Push((_root, 0));

        while (stack.Count > 0) {
            var (node, i) = stack.Pop();
            if (i < node.KeyCount) {
                if (!node.IsLeaf) {
                    stack.Push((node, i + 1));
                    stack.Push((node.Children[i], 0));
                } else {
                    yield return new KeyValuePair<TKey, TValue>(node.KeyValues[i].Key, node.KeyValues[i].Value);
                    stack.Push((node, i + 1));
                }
            } else if (!node.IsLeaf && i == node.KeyCount) {
                stack.Push((node.Children[node.KeyCount], 0));
            }
        }
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    #endregion

    #region Node

    private class Node {
        private readonly int _degree;
        private readonly IComparer<TKey> _comparer;

        public readonly (TKey Key, TValue Value)[] KeyValues;
        public readonly Node[] Children;

        public int KeyCount { get; private set; }

        public bool IsLeaf { get; }

        public Node(int degree, bool leaf, IComparer<TKey> comparer) {
            _degree = degree;
            _comparer = comparer;
            IsLeaf = leaf;
            KeyValues = new (TKey, TValue)[2 * _degree - 1];
            Children = new Node[2 * _degree];
        }

        public bool TryFind(TKey key, [MaybeNullWhen(false)] out TValue value) {
            int i = 0;
            while (i < KeyCount && _comparer.Compare(key, KeyValues[i].Key) > 0) {
                i += 1;
            }
            if (i < KeyCount && _comparer.Compare(key, KeyValues[i].Key) == 0) {
                value = KeyValues[i].Value;
                return true;
            }
            if (IsLeaf) {
                value = default;
                return false;
            }
            return Children[i].TryFind(key, out value);
        }

        public void InsertNonFull(TKey key, TValue value) {
            int i = KeyCount - 1;

            if (IsLeaf) {
                // Move keys right to insert new key
                while (i >= 0 && _comparer.Compare(key, KeyValues[i].Key) < 0) {
                    KeyValues[i + 1] = KeyValues[i];
                    i -= 1;
                }

                // For duplicates: insert AFTER equal keys
                int insertPos = i + 1;
                while (insertPos < KeyCount && _comparer.Compare(key, KeyValues[insertPos].Key) == 0) {
                    insertPos += 1;
                }
                for (int j = KeyCount; j > insertPos; j--) {
                    KeyValues[j] = KeyValues[j - 1];
                }

                KeyValues[insertPos] = (key, value);
                KeyCount++;
            } else {
                while (i >= 0 && _comparer.Compare(key, KeyValues[i].Key) < 0) {
                    i -= 1;
                }
                i += 1;

                if (Children[i].KeyCount == 2 * _degree - 1) {
                    SplitChild(i);
                    if (_comparer.Compare(key, KeyValues[i].Key) > 0) {
                        i += 1;
                    }
                }
                Children[i].InsertNonFull(key, value);
            }
        }

        public void SplitChild(int i) {
            var y = Children[i];
            var z = new Node(_degree, y.IsLeaf, _comparer) {
                KeyCount = _degree - 1
            };

            //y.Keys.AsSpan(_degree, _degree - 1).CopyTo(z.Keys.AsSpan());
            //y.Values.AsSpan(_degree, _degree - 1).CopyTo(z.Values.AsSpan());

            for (int j = 0; j < _degree - 1; j++) {
                z.KeyValues[j] = y.KeyValues[j + _degree];
            }
            if (!y.IsLeaf) {
                for (int j = 0; j < _degree; j++) {
                    z.Children[j] = y.Children[j + _degree];
                }
            }
            y.KeyCount = _degree - 1;
            for (int j = KeyCount; j >= i + 1; j--) {
                Children[j + 1] = Children[j];
            }
            Children[i + 1] = z;
            for (int j = KeyCount - 1; j >= i; j--) {
                KeyValues[j + 1] = KeyValues[j];
            }
            KeyValues[i] = y.KeyValues[_degree - 1];
            KeyCount++;
        }

        public void Traverse(Action<TKey, TValue> action) {
            int i;
            for (i = 0; i < KeyCount; i++) {
                if (!IsLeaf) {
                    Children[i].Traverse(action);
                }
                action(KeyValues[i].Key, KeyValues[i].Value);
            }
            if (!IsLeaf) {
                Children[i].Traverse(action);
            }
        }

        public void CollectAll(TKey key, List<TValue> results) {
            int i = 0;
            while (i < KeyCount && _comparer.Compare(key, KeyValues[i].Key) > 0) {
                i += 1;
            }
            for (int j = i; j < KeyCount; j++) {
                if (_comparer.Compare(KeyValues[j].Key, key) == 0) {
                    results.Add(KeyValues[j].Value);
                } else
                    break;
            }
            if (!IsLeaf) {
                for (int k = 0; k <= KeyCount; k++) {
                    Children[k].CollectAll(key, results);
                }
            }
        }

        public bool Delete(TKey key) {
            // For simplicity, only deletes first matching occurrence
            int idx = 0;
            while (idx < KeyCount && _comparer.Compare(key, KeyValues[idx].Key) > 0) {
                idx += 1;
            }
            if (idx < KeyCount && _comparer.Compare(key, KeyValues[idx].Key) == 0) {
                RemoveFromLeaf(idx);
                return true;
            }
            if (IsLeaf)
                return false;
            return Children[idx].Delete(key);
        }

        private void RemoveFromLeaf(int idx) {
            for (int i = idx + 1; i < KeyCount; i++) {
                KeyValues[i - 1] = KeyValues[i];
            }
            KeyCount -= 1;
        }
    }

    #endregion
}
