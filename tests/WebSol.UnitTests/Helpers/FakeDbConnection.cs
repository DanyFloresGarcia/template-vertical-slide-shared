using System.Data;
using System.Data.Common;

namespace WebSol.UnitTests.Helpers;

/// <summary>
/// Minimal fake DbConnection that captures the last command text and returns empty results.
/// </summary>
public sealed class FakeDbConnection : DbConnection
{
    public string? LastCommandText { get; private set; }
    public string[]? ResultColumns { get; set; }
    public List<object?[]>? ResultRows { get; set; }

    private string _connectionString = string.Empty;
    public override string ConnectionString
    {
        get => _connectionString;
        set => _connectionString = value;
    }

    public override string Database => "test";
    public override string DataSource => "localhost";
    public override string ServerVersion => "1.0";
    public override ConnectionState State => ConnectionState.Open;

    public override void ChangeDatabase(string databaseName) { }
    public override void Close() { }
    public override void Open() { }
    protected override DbTransaction BeginDbTransaction(IsolationLevel isolationLevel) => throw new NotSupportedException();

    protected override DbCommand CreateDbCommand() => new FakeDbCommand(this);

    internal void CaptureCommandText(string commandText) => LastCommandText = commandText;
}

public sealed class FakeDbCommand : DbCommand
{
    private readonly FakeDbConnection _connection;
    private string _commandText = string.Empty;

    public FakeDbCommand(FakeDbConnection connection)
    {
        _connection = connection;
        DbConnection = connection;
    }

    public override string CommandText
    {
        get => _commandText;
        set
        {
            _commandText = value;
            _connection.CaptureCommandText(value);
        }
    }

    public override int CommandTimeout { get; set; }
    public override CommandType CommandType { get; set; }
    public override bool DesignTimeVisible { get; set; }
    public override UpdateRowSource UpdatedRowSource { get; set; }
    protected override DbConnection? DbConnection { get; set; }
    protected override DbParameterCollection DbParameterCollection { get; } = new FakeParameterCollection();
    protected override DbTransaction? DbTransaction { get; set; }

    public override void Cancel() { }
    public override int ExecuteNonQuery() => 0;
    public override object? ExecuteScalar() => null;
    public override void Prepare() { }
    protected override DbParameter CreateDbParameter() => new FakeDbParameter();
    protected override DbDataReader ExecuteDbDataReader(CommandBehavior behavior)
    {
        var conn = (FakeDbConnection)DbConnection!;
        if (conn.ResultColumns is not null && conn.ResultRows is not null)
            return new FakeDataReader(conn.ResultColumns, conn.ResultRows);
        return new FakeDataReader();
    }

    protected override Task<DbDataReader> ExecuteDbDataReaderAsync(CommandBehavior behavior, CancellationToken cancellationToken)
        => Task.FromResult<DbDataReader>(ExecuteDbDataReader(behavior));
}

public sealed class FakeDbParameter : DbParameter
{
    public override DbType DbType { get; set; }
    public override ParameterDirection Direction { get; set; }
    public override bool IsNullable { get; set; }
    public override string ParameterName { get; set; } = string.Empty;
    public override string SourceColumn { get; set; } = string.Empty;
    public override DataRowVersion SourceVersion { get; set; }
    public override object? Value { get; set; }
    public override bool SourceColumnNullMapping { get; set; }
    public override int Size { get; set; }
    public override void ResetDbType() { }
}

public sealed class FakeParameterCollection : DbParameterCollection
{
    private readonly List<DbParameter> _items = [];

    public override int Count => _items.Count;
    public override object SyncRoot => this;

    public override int Add(object value) { _items.Add((DbParameter)value); return _items.Count - 1; }
    public override void AddRange(Array values) { foreach (var v in values) Add(v); }
    public override void Clear() => _items.Clear();
    public override bool Contains(object value) => _items.Contains(value);
    public override bool Contains(string value) => _items.Any(p => p.ParameterName == value);
    public override void CopyTo(Array array, int index) => throw new NotSupportedException();
    public override System.Collections.IEnumerator GetEnumerator() => _items.GetEnumerator();
    public override int IndexOf(object value) => _items.IndexOf((DbParameter)value);
    public override int IndexOf(string parameterName) => _items.FindIndex(p => p.ParameterName == parameterName);
    public override void Insert(int index, object value) => _items.Insert(index, (DbParameter)value);
    public override void Remove(object value) => _items.Remove((DbParameter)value);
    public override void RemoveAt(int index) => _items.RemoveAt(index);
    public override void RemoveAt(string parameterName) => _items.RemoveAll(p => p.ParameterName == parameterName);
    protected override DbParameter GetParameter(int index) => _items[index];
    protected override DbParameter GetParameter(string parameterName) => _items.First(p => p.ParameterName == parameterName);
    protected override void SetParameter(int index, DbParameter value) => _items[index] = value;
    protected override void SetParameter(string parameterName, DbParameter value)
    {
        var idx = IndexOf(parameterName);
        if (idx >= 0) _items[idx] = value;
    }
}

public sealed class FakeDataReader : DbDataReader
{
    private readonly string[] _columns;
    private readonly List<object?[]> _rows;
    private int _currentRow = -1;

    public FakeDataReader() : this([], []) { }

    public FakeDataReader(string[] columns, List<object?[]> rows)
    {
        _columns = columns;
        _rows = rows;
    }

    public override int FieldCount => _columns.Length;
    public override int RecordsAffected => 0;
    public override bool HasRows => _rows.Count > 0;
    public override bool IsClosed => false;
    public override int Depth => 0;
    public override object this[int ordinal] => GetValue(ordinal);
    public override object this[string name] => GetValue(GetOrdinal(name));
    public override bool GetBoolean(int ordinal) => (bool)_rows[_currentRow][ordinal]!;
    public override byte GetByte(int ordinal) => (byte)_rows[_currentRow][ordinal]!;
    public override long GetBytes(int ordinal, long dataOffset, byte[]? buffer, int bufferOffset, int length) => 0;
    public override char GetChar(int ordinal) => (char)_rows[_currentRow][ordinal]!;
    public override long GetChars(int ordinal, long dataOffset, char[]? buffer, int bufferOffset, int length) => 0;
    public override string GetDataTypeName(int ordinal) => GetFieldType(ordinal).Name;
    public override DateTime GetDateTime(int ordinal) => (DateTime)_rows[_currentRow][ordinal]!;
    public override decimal GetDecimal(int ordinal) => (decimal)_rows[_currentRow][ordinal]!;
    public override double GetDouble(int ordinal) => (double)_rows[_currentRow][ordinal]!;
    public override System.Collections.IEnumerator GetEnumerator() => _rows.GetEnumerator();
    public override Type GetFieldType(int ordinal)
    {
        if (_currentRow < 0 || _currentRow >= _rows.Count)
        {
            // Dapper calls GetFieldType before Read() — use first row for type inference
            if (_rows.Count > 0)
                return _rows[0][ordinal]?.GetType() ?? typeof(object);
            return typeof(object);
        }
        return _rows[_currentRow][ordinal]?.GetType() ?? typeof(object);
    }
    public override float GetFloat(int ordinal) => (float)_rows[_currentRow][ordinal]!;
    public override Guid GetGuid(int ordinal) => (Guid)_rows[_currentRow][ordinal]!;
    public override short GetInt16(int ordinal) => (short)_rows[_currentRow][ordinal]!;
    public override int GetInt32(int ordinal) => (int)_rows[_currentRow][ordinal]!;
    public override long GetInt64(int ordinal) => (long)_rows[_currentRow][ordinal]!;
    public override string GetName(int ordinal) => _columns[ordinal];
    public override int GetOrdinal(string name) => Array.FindIndex(_columns, c => c.Equals(name, StringComparison.OrdinalIgnoreCase));
    public override string GetString(int ordinal) => (string)_rows[_currentRow][ordinal]!;
    public override object GetValue(int ordinal) => _rows[_currentRow][ordinal] ?? DBNull.Value;
    public override int GetValues(object[] values)
    {
        var row = _rows[_currentRow];
        var count = Math.Min(values.Length, row.Length);
        for (var i = 0; i < count; i++) values[i] = row[i] ?? DBNull.Value;
        return count;
    }
    public override bool IsDBNull(int ordinal) => _rows[_currentRow][ordinal] is null;
    public override bool NextResult() => false;
    public override bool Read()
    {
        _currentRow++;
        return _currentRow < _rows.Count;
    }
    public override Task<bool> ReadAsync(CancellationToken cancellationToken) => Task.FromResult(Read());
}
