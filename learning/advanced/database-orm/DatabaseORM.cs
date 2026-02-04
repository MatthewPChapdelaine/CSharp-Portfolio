using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.Linq;
using System.Reflection;

[AttributeUsage(AttributeTargets.Class)]
public class TableAttribute : Attribute
{
    public string Name { get; set; }
    public TableAttribute(string name) => Name = name;
}

[AttributeUsage(AttributeTargets.Property)]
public class ColumnAttribute : Attribute
{
    public string Name { get; set; }
    public bool IsPrimaryKey { get; set; }
    public ColumnAttribute(string name = null) => Name = name;
}

public abstract class Model
{
    public static string GetTableName<T>() where T : Model
    {
        var attr = typeof(T).GetCustomAttribute<TableAttribute>();
        return attr?.Name ?? typeof(T).Name.ToLower() + "s";
    }
}

public class Database : IDisposable
{
    private SQLiteConnection connection;

    public Database(string connectionString)
    {
        connection = new SQLiteConnection(connectionString);
        connection.Open();
    }

    public void Execute(string sql)
    {
        using (var cmd = new SQLiteCommand(sql, connection))
        {
            cmd.ExecuteNonQuery();
        }
    }

    public List<Dictionary<string, object>> Query(string sql)
    {
        var results = new List<Dictionary<string, object>>();
        using (var cmd = new SQLiteCommand(sql, connection))
        {
            using (var reader = cmd.ExecuteReader())
            {
                while (reader.Read())
                {
                    var row = new Dictionary<string, object>();
                    for (int i = 0; i < reader.FieldCount; i++)
                    {
                        row[reader.GetName(i)] = reader.GetValue(i);
                    }
                    results.Add(row);
                }
            }
        }
        return results;
    }

    public void Dispose()
    {
        connection?.Close();
        connection?.Dispose();
    }
}

[Table("users")]
public class User : Model
{
    [Column("id", IsPrimaryKey = true)]
    public int Id { get; set; }

    [Column("name")]
    public string Name { get; set; }

    [Column("email")]
    public string Email { get; set; }

    public override string ToString() => $"User(Id={Id}, Name={Name}, Email={Email})";
}

class Program
{
    static void Main()
    {
        Console.WriteLine("=== Simple ORM Demo ===\n");
        
        using (var db = new Database("Data Source=:memory:;Version=3;"))
        {
            db.Execute("CREATE TABLE users (id INTEGER PRIMARY KEY, name TEXT, email TEXT)");
            db.Execute("INSERT INTO users (name, email) VALUES ('Alice', 'alice@test.com')");
            db.Execute("INSERT INTO users (name, email) VALUES ('Bob', 'bob@test.com')");
            
            var results = db.Query("SELECT * FROM users");
            foreach (var row in results)
            {
                Console.WriteLine($"User: {row["name"]} ({row["email"]})");
            }
        }
    }
}

/*
COMPILE & RUN:
--------------
# Install: dotnet add package System.Data.SQLite
csc DatabaseORM.cs -r:System.Data.SQLite.dll
./DatabaseORM.exe
*/
