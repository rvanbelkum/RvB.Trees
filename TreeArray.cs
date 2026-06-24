using System.Diagnostics;

namespace RvB.Trees;

/// <summary>
/// Represents a tree structure where nodes are stored in a contiguous array for efficient memory usage.
/// </summary>
/// <remarks>This class provides methods to add, remove, and traverse nodes in a tree structure. Each node can
/// have a single parent and multiple children. The tree is implemented using an array-based storage mechanism, which
/// allows for efficient memory allocation and traversal.</remarks>
/// <typeparam name="T">The type of value stored in each node of the tree.</typeparam>
[DebuggerDisplay("Count = {Count}, Capacity = {Capacity}")]
public sealed class TreeArray<T> {
    private const int NoIndex = -1;
    private const int FreeNodeParent = -2;

    private (int Parent, int NextSibling, int PrevSibling, int FirstChild, T Value)[] _storage;
    private int _rootIndex;
    private int _freeIndex;
    private uint _unusedIndex;
    private int _count;

    public TreeArray(int capacity) {
        ArgumentOutOfRangeException.ThrowIfNegative(capacity, nameof(capacity));
        _storage = new (int, int, int, int, T)[capacity];
        _rootIndex = NoIndex;
        _freeIndex = NoIndex;
        _unusedIndex = 0;
        _count = 0;
    }

    public int Count => _count;

    public int Capacity => _storage.Length;

    public uint AddRoot(T value) {
        var index = AllocateFreeIndex();
        if (_rootIndex == NoIndex) {
            _storage[index] = (NoIndex, NoIndex, NoIndex, NoIndex, value);
            _rootIndex = index;
        } else {
            // Old root becomes child of new node
            _storage[index] = (NoIndex, NoIndex, NoIndex, _rootIndex, value);
            _storage[_rootIndex].Parent = index;
            _rootIndex = index;
        }
        _count += 1;
        return (uint)index;
    }

    public uint AddChild(uint nodeId, T value) {
        if (nodeId < _unusedIndex) {
            ref var parentNode = ref _storage[nodeId];
            if (parentNode.Parent != FreeNodeParent) {
                var index = AllocateFreeIndex();
                int nextSibling;
                if (parentNode.FirstChild == NoIndex) {
                    nextSibling = NoIndex;
                } else {
                    nextSibling = parentNode.FirstChild;
                    _storage[nextSibling].PrevSibling = index;
                }
                parentNode.FirstChild = index;
                _storage[index] = ((int)nodeId, nextSibling, NoIndex, NoIndex, value);
                _count += 1;
                return (uint)index;
            }
        }
        throw new ArgumentOutOfRangeException(nameof(nodeId));
    }

    public T GetValue(uint nodeId) {
        if (nodeId < _unusedIndex) {
            var (parentIndex, _, _, _, value) = _storage[nodeId];
            if (parentIndex != FreeNodeParent) {
                return value;
            }
        }
        throw new ArgumentOutOfRangeException(nameof(nodeId));
    }

    public (uint Id, T Value) GetNode(uint nodeId) {
        if (nodeId < _unusedIndex) {
            var parentIndex = _storage[nodeId].Parent;
            if (parentIndex != FreeNodeParent) {
                return ((uint)parentIndex, _storage[parentIndex].Value);
            }
        }
        throw new ArgumentOutOfRangeException(nameof(nodeId));
    }

    public (uint Id, T Value) GetChildNode(uint nodeId, int index) {
        ArgumentOutOfRangeException.ThrowIfNegative(index, nameof(index));
        if (nodeId < _unusedIndex) {
            var parentIndex = _storage[nodeId].Parent;
            if (parentIndex != FreeNodeParent) {
                var child = _storage[parentIndex].FirstChild;
                while (index > 0 && child != NoIndex) {
                    child = _storage[child].NextSibling;
                    index -= 1;
                }
                if (index == 0)
                    return ((uint)child, _storage[child].Value);
                throw new ArgumentOutOfRangeException(nameof(index));
            }
        }
        throw new ArgumentOutOfRangeException(nameof(nodeId));
    }

    public IEnumerable<(uint Id, T Value)> GetChildNodes(uint nodeId) {
        if (nodeId < _unusedIndex) {
            var (parentIndex, _, _, childIndex, _) = _storage[nodeId];
            if (parentIndex != FreeNodeParent) {
                while (childIndex != NoIndex) {
                    var (_, nextChildIndex, _, _, value) = _storage[childIndex];
                    yield return ((uint)childIndex, value);
                    childIndex = nextChildIndex;
                }
            }
        }
        throw new ArgumentOutOfRangeException(nameof(nodeId));
    }

    public bool RemoveNode(uint nodeId) {
        if (nodeId < _unusedIndex) {
            ref var node = ref _storage[nodeId];
            if (node.Parent != FreeNodeParent) {
                var child = node.FirstChild;
                while (child != NoIndex) {
                    RemoveNode((uint)child);
                    child = node.FirstChild;
                }
                if (node.Parent != NoIndex && _storage[node.Parent].FirstChild == nodeId) {
                    _storage[node.Parent].FirstChild = node.NextSibling;
                }
                if (node.PrevSibling != NoIndex) {
                    _storage[node.PrevSibling].NextSibling = node.NextSibling;
                }
                if (node.NextSibling != NoIndex) {
                    _storage[node.NextSibling].PrevSibling = node.PrevSibling;
                }
                if (nodeId == _rootIndex) {
                    _rootIndex = NoIndex;
                }
                // Add the node to the front of the free list
                _storage[nodeId] = (FreeNodeParent, _freeIndex, NoIndex, NoIndex, default!);
                _freeIndex = (int)nodeId;

                _count -= 1;
                return true;
            }
        }
        return false;
    }

    public void Traverse(uint nodeId, Action<TreeArray<T>, uint, T> visit) {
        if (nodeId < _unusedIndex) {
            if (_storage[nodeId].Parent != FreeNodeParent) {
                Traverse((int)nodeId, visit);
                return;
            }
        }
        throw new ArgumentOutOfRangeException(nameof(nodeId));
    }

    private void Traverse(int nodeIndex, Action<TreeArray<T>, uint, T> visit) {
        visit(this, (uint)nodeIndex, _storage[nodeIndex].Value);
        var child = _storage[nodeIndex].FirstChild;
        while (child != NoIndex) {
            Traverse(child, visit);
            child = _storage[child].NextSibling;
        }
    }

    private int AllocateFreeIndex() {
        if (_freeIndex != NoIndex) {
            var free = _freeIndex;
            _freeIndex = _storage[_freeIndex].NextSibling;
            return free;
        }
        if (_unusedIndex == _storage.Length) {
            Debug.Assert(_count == _storage.Length);
            // Make more space
            var length = int.Max(4, _storage.Length * 2);
            var storage = new (int, int, int, int, T)[length];
            Array.Copy(_storage, storage, _storage.Length);
            _storage = storage;
        }
        return (int)_unusedIndex++;
    }
}
