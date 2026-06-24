using System.Diagnostics.CodeAnalysis;

namespace RvB.Trees;

public interface IAVLTree<TKey, TValue> {
    TValue? this[TKey key] { get; set; }

    void Clear();
    bool ContainsKey(TKey key);
    void Delete(TKey key);
    ref TValue? GetValueRefOrAddDefault(TKey key, out bool exists);
    void Insert(TKey key, TValue? value);
    bool TryGetValue(TKey key, [MaybeNullWhen(false)] out TValue? result);
}