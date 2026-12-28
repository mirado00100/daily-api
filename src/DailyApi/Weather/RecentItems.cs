namespace DailyApi.Weather;

/// <summary>A limited number of items. When full, adding one drops the least recently used. Not safe for simultaneous use.</summary>
internal sealed class RecentItems<TKey, T>(int capacity)
    where TKey : struct, IEquatable<TKey>
    where T : class
{
    private readonly Dictionary<TKey, LinkedListNode<(TKey Key, T Item)>> _items = [];
    private readonly LinkedList<(TKey Key, T Item)> _latestUsedFirst = new();

    public T? Use(TKey key)
    {
        if (!_items.TryGetValue(key, out var node))
        {
            return null;
        }

        _latestUsedFirst.Remove(node);
        _latestUsedFirst.AddFirst(node);
        return node.Value.Item;
    }

    public void Add(TKey key, T item)
    {
        if (_items.Count >= capacity && _latestUsedFirst.Last is { } oldest)
        {
            Remove(oldest.Value.Key);
        }

        _items.Add(key, _latestUsedFirst.AddFirst((key, item)));
    }

    public void Remove(TKey key)
    {
        if (_items.Remove(key, out var node))
        {
            _latestUsedFirst.Remove(node);
        }
    }
}
