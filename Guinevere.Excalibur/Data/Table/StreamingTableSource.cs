using System.Globalization;

namespace Guinevere;

/// <summary>
/// An append-only source for rows that arrive over time, such as a log or a feed. Any thread may
/// <see cref="Append"/>; the table reads on the UI thread without locks. Rows live in fixed-size chunks, so the
/// rows in view stay put while producers append.
/// </summary>
/// <remarks>
/// <para>
/// Appended rows are counted at once but published at the start of the next frame (<see cref="BeginFrame"/>), so a
/// frame sees one fixed count whatever the producers do meanwhile. The first append after a publish raises
/// <see cref="Invalidated"/>, and further appends stay quiet until the next frame has published, so a burst of any
/// size asks for one frame, never one per row.
/// </para>
/// <para>
/// A row's identity is its sequence number, the order it was appended in, which never changes.
/// </para>
/// </remarks>
/// <typeparam name="TRow">The type of a row.</typeparam>
public sealed class StreamingTableSource<TRow> : ISortableTableViewSource<TRow>, ITableRowLookup
{
    const int ChunkShift = 12;
    const int ChunkSize = 1 << ChunkShift;
    const int ChunkMask = ChunkSize - 1;

    readonly object _gate = new();
    readonly int _maxRows;
    readonly TRow[]?[]? _pendingChunks;
    readonly TRow[]?[]? _publishedChunks;
    readonly long[]? _pendingChunkIds;
    long _total;
    long _publishedFirst;

    // The directory of chunks. It is replaced when it fills (copying references, never rows), and a chunk is filled
    // before the count that covers it is published, so a reader that saw the count sees its chunk.
    TRow[]?[] _chunks = new TRow[]?[16];

    // Written under the gate and published with a volatile write; read by the UI thread at the start of a frame.
    int _count;

    // The snapshot a frame reads from; written and read on the UI thread.
    int _published;
    long _lastFrame = -1;
    int _notified;
    int[] _order = [];
    int[] _positions = [];
    int _sortedCount;
    long _sortFirst;
    long _sortEnd;
    long _compactedFirst;
    TableSort[] _pendingKeys = [];
    int _pendingKeyCount;
    bool _pendingSort;
    TableColumn<TRow>[] _sortColumns = [];
    bool[] _descending = [];
    Comparer<int>? _comparer;

    internal long SortVersion { get; private set; }
    internal bool HasSortedRows => _sortedCount > 0;

    /// <summary>Creates a source that retains all rows.</summary>
    public StreamingTableSource() { }

    /// <summary>Creates a source that retains at most <paramref name="maxRows"/> rows.</summary>
    public StreamingTableSource(int maxRows)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxRows);
        _maxRows = maxRows;
        var slots = (int)(((long)maxRows + ChunkMask) / ChunkSize) + 1;
        _pendingChunks = new TRow[]?[slots];
        _publishedChunks = new TRow[]?[slots];
        _pendingChunkIds = new long[slots];
        Array.Fill(_pendingChunkIds, -1);
    }

    /// <inheritdoc />
    public int RowCount => _published;

    /// <summary>Whether more rows are on their way; set it on the UI thread.</summary>
    public bool IsLoading { get; set; }

    /// <summary>The number of rows appended so far, including those not yet published to the table.</summary>
    /// <remarks>Saturates at <see cref="int.MaxValue"/>.</remarks>
    public int AppendedCount => (int)Math.Min(TotalAppendedCount, int.MaxValue);

    /// <summary>The total number of rows appended, including unpublished rows.</summary>
    public long TotalAppendedCount => Volatile.Read(ref _total);

    /// <summary>The oldest retained sequence in the published snapshot, independent of sort order.</summary>
    public long FirstRetainedSequence => _publishedFirst;

    /// <inheritdoc />
    public event EventHandler? Invalidated;

    /// <inheritdoc />
    public TRow this[int index]
    {
        get
        {
            if ((uint)index >= (uint)_published)
            {
                throw new ArgumentOutOfRangeException(nameof(index), index,
                    $"The published snapshot has {_published} rows.");
            }

            return GetRow(GetSequenceUnchecked(index));
        }
    }

    /// <inheritdoc />
    public RowIdentity GetRowIdentity(int index)
    {
        if ((uint)index >= (uint)_published)
        {
            throw new ArgumentOutOfRangeException(nameof(index), index, $"The published snapshot has {_published} rows.");
        }

        return new RowIdentity(GetSequenceUnchecked(index).ToString(CultureInfo.InvariantCulture));
    }

    /// <inheritdoc />
    public int IndexOf(RowIdentity identity) =>
        long.TryParse(identity.Key, NumberStyles.None, CultureInfo.InvariantCulture, out var sequence)
            ? IndexOfSequence(sequence)
            : -1;

    internal bool IsExpired(string key) =>
        long.TryParse(key, NumberStyles.None, CultureInfo.InvariantCulture, out var sequence)
        && sequence < _publishedFirst;

    internal long GetSequence(int index)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual((uint)index, (uint)_published);
        return GetSequenceUnchecked(index);
    }

    internal int IndexOfSequence(long sequence)
    {
        if (sequence < _publishedFirst || sequence - _publishedFirst >= _published)
        {
            return -1;
        }

        return _sortedCount > 0 && sequence < _sortEnd
            ? _positions[(int)(sequence - _sortFirst)]
            : _sortedCount + (int)(sequence - Math.Max(_publishedFirst, _sortEnd));
    }

    long GetSequenceUnchecked(int index) => index < _sortedCount
        ? _sortFirst + _order[index]
        : Math.Max(_publishedFirst, _sortEnd) + index - _sortedCount;

    /// <inheritdoc />
    public void BeginFrame(long frame)
    {
        if (frame == _lastFrame)
        {
            return;
        }

        _lastFrame = frame;

        // Publish and re-arm under the producer lock so every later append can request another frame.
        bool sort;
        lock (_gate)
        {
            Interlocked.Exchange(ref _notified, 0);
            if (_maxRows == 0)
            {
                _published = _count;
            }
            else
            {
                _published = (int)Math.Min(_total, _maxRows);
                _publishedFirst = _total - _published;
                if (_publishedFirst + _published != _publishedTotal)
                {
                    Array.Copy(_pendingChunks!, _publishedChunks!, _pendingChunks!.Length);
                }
            }

            _publishedTotal = _total;
            sort = _pendingSort;
            _pendingSort = false;
            if (sort)
            {
                SetSortKeys();
            }
        }

        if (sort)
        {
            SortVersion++;
            Resort();
        }
        else
        {
            CompactOrder();
        }
    }

    long _publishedTotal;

    /// <summary>Orders retained rows at the next frame; later rows follow in arrival order until the next sort.</summary>
    /// <param name="keys">The sort keys, or an empty list to restore arrival order.</param>
    public void ApplySort(IReadOnlyList<TableSort> keys)
    {
        ArgumentNullException.ThrowIfNull(keys);
        for (var i = 0; i < keys.Count; i++)
        {
            if (keys[i].Column is not TableColumn<TRow> column || !column.Sortable)
            {
                throw new ArgumentException("Each key must be a sortable column over this row type.", nameof(keys));
            }
        }

        lock (_gate)
        {
            if (_pendingKeys.Length < keys.Count)
            {
                _pendingKeys = new TableSort[keys.Count];
            }
            else if (_pendingKeyCount > keys.Count)
            {
                Array.Clear(_pendingKeys, keys.Count, _pendingKeyCount - keys.Count);
            }

            for (var i = 0; i < keys.Count; i++)
            {
                _pendingKeys[i] = keys[i];
            }

            _pendingKeyCount = keys.Count;
            _pendingSort = true;
        }

        Notify();
    }

    void SetSortKeys()
    {
        if (_sortColumns.Length != _pendingKeyCount)
        {
            _sortColumns = new TableColumn<TRow>[_pendingKeyCount];
            _descending = new bool[_pendingKeyCount];
        }

        for (var i = 0; i < _pendingKeyCount; i++)
        {
            _sortColumns[i] = (TableColumn<TRow>)_pendingKeys[i].Column;
            _descending[i] = _pendingKeys[i].Direction == TableSortDirection.Descending;
        }

        Array.Clear(_pendingKeys, 0, _pendingKeyCount);
        _pendingKeyCount = 0;
    }

    void CompactOrder()
    {
        if (_sortedCount == 0 || _publishedFirst <= _compactedFirst)
        {
            return;
        }

        if (_publishedFirst >= _sortEnd)
        {
            _sortedCount = 0;
            return;
        }

        var count = 0;
        for (var i = 0; i < _sortedCount; i++)
        {
            var offset = _order[i];
            if (_sortFirst + offset >= _publishedFirst)
            {
                _order[count] = offset;
                _positions[offset] = count++;
            }
        }

        _sortedCount = count;
        _compactedFirst = _publishedFirst;
    }

    void Resort()
    {
        _sortedCount = 0;
        _sortFirst = _publishedFirst;
        _compactedFirst = _publishedFirst;
        _sortEnd = _publishedFirst;
        if (_sortColumns.Length == 0 || _published == 0)
        {
            return;
        }

        if (_order.Length < _published)
        {
            _order = new int[_published];
            _positions = new int[_published];
        }

        for (var i = 0; i < _published; i++)
        {
            _order[i] = i;
        }

        _comparer ??= Comparer<int>.Create(CompareOffsets);
        Array.Sort(_order, 0, _published, _comparer);
        _sortEnd += _published;
        _sortedCount = _published;
        for (var i = 0; i < _sortedCount; i++)
        {
            _positions[_order[i]] = i;
        }
    }

    int CompareOffsets(int left, int right)
    {
        var a = GetRow(_sortFirst + left);
        var b = GetRow(_sortFirst + right);
        for (var i = 0; i < _sortColumns.Length; i++)
        {
            var result = _descending[i] ? _sortColumns[i].Compare(b, a) : _sortColumns[i].Compare(a, b);
            if (result != 0)
            {
                return result;
            }
        }

        return left.CompareTo(right);
    }

    /// <summary>Adds a row at the end. Safe to call from any thread.</summary>
    /// <param name="row">The row.</param>
    public void Append(TRow row)
    {
        lock (_gate)
        {
            Add(row);
        }

        Notify();
    }

    /// <summary>
    /// Adds rows at the end, in order and together: a frame sees all of them or none of them. Safe to call from any
    /// thread. The enumeration runs under the lock, so pass a collection, not a slow generator.
    /// </summary>
    /// <param name="rows">The rows.</param>
    public void AppendRange(IEnumerable<TRow> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        var changed = false;
        try
        {
            lock (_gate)
            {
                foreach (var row in rows)
                {
                    Add(row);
                    changed = true;
                }
            }
        }
        finally
        {
            if (changed)
            {
                Notify();
            }
        }
    }

    void Add(TRow row)
    {
        if (_total == long.MaxValue)
        {
            throw new InvalidOperationException("The streaming source sequence limit has been reached.");
        }

        if (_maxRows != 0)
        {
            var chunkId = _total >> ChunkShift;
            var slot = (int)(chunkId % _pendingChunks!.Length);
            if (_pendingChunkIds![slot] != chunkId)
            {
                _pendingChunks[slot] = new TRow[ChunkSize];
                _pendingChunkIds[slot] = chunkId;
            }

            _pendingChunks[slot]![(int)(_total & ChunkMask)] = row;
            Volatile.Write(ref _total, _total + 1);
            return;
        }

        var index = _count;
        if (index == int.MaxValue)
        {
            throw new InvalidOperationException("A streaming source holds at most 2,147,483,647 rows.");
        }

        var chunkIndex = index >> ChunkShift;
        if (chunkIndex == _chunks.Length)
        {
            var larger = new TRow[]?[_chunks.Length * 2];
            Array.Copy(_chunks, larger, _chunks.Length);
            Volatile.Write(ref _chunks, larger);
        }

        var chunk = _chunks[chunkIndex] ??= new TRow[ChunkSize];
        chunk[index & ChunkMask] = row;
        Volatile.Write(ref _count, index + 1);
        Volatile.Write(ref _total, _total + 1);
    }

    TRow GetRow(long sequence)
    {
        if (_maxRows == 0)
        {
            return Volatile.Read(ref _chunks)[(int)(sequence >> ChunkShift)]![(int)(sequence & ChunkMask)];
        }

        var slot = (int)((sequence >> ChunkShift) % _publishedChunks!.Length);
        return _publishedChunks[slot]![(int)(sequence & ChunkMask)];
    }

    void Notify()
    {
        if (Interlocked.Exchange(ref _notified, 1) == 0)
        {
            Invalidated?.Invoke(this, EventArgs.Empty);
        }
    }
}
