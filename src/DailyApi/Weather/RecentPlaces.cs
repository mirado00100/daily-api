namespace DailyApi.Weather;

/// <summary>A limited number of places. When full, adding one drops the least recently used. Not safe for simultaneous use.</summary>
internal sealed class RecentPlaces<T>(int capacity)
    where T : class
{
    private readonly Dictionary<Coordinates, LinkedListNode<(Coordinates Coordinates, T Place)>> _places = [];
    private readonly LinkedList<(Coordinates Coordinates, T Place)> _latestUsedFirst = new();

    public T? Use(Coordinates coordinates)
    {
        if (!_places.TryGetValue(coordinates, out var node))
        {
            return null;
        }

        _latestUsedFirst.Remove(node);
        _latestUsedFirst.AddFirst(node);
        return node.Value.Place;
    }

    public void Add(Coordinates coordinates, T place)
    {
        if (_places.Count >= capacity && _latestUsedFirst.Last is { } oldest)
        {
            Remove(oldest.Value.Coordinates);
        }

        _places.Add(coordinates, _latestUsedFirst.AddFirst((coordinates, place)));
    }

    public void Remove(Coordinates coordinates)
    {
        if (_places.Remove(coordinates, out var node))
        {
            _latestUsedFirst.Remove(node);
        }
    }
}
