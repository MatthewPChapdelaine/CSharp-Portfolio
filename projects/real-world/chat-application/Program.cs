using System.Net;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Collections.Concurrent;
using Microsoft.Data.Sqlite;

// ==================== Data Models ====================
public class ChatMessage
{
    public int Id { get; set; }
    public string RoomName { get; set; } = string.Empty;
    public string Username { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public DateTime Timestamp { get; set; }
    public bool IsPrivate { get; set; }
    public string? ToUsername { get; set; }
}

public class ChatRoom
{
    public string Name { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public string CreatedBy { get; set; } = string.Empty;
}

public class ConnectedUser
{
    public WebSocket Socket { get; set; } = null!;
    public string Username { get; set; } = string.Empty;
    public string CurrentRoom { get; set; } = "general";
    public DateTime ConnectedAt { get; set; }
}

// ==================== Database Manager ====================
public class ChatDatabase
{
    private readonly string _connectionString;

    public ChatDatabase(string dbPath = "chat.db")
    {
        _connectionString = $"Data Source={dbPath}";
        InitializeDatabase();
    }

    private void InitializeDatabase()
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();

        var createTables = @"
            CREATE TABLE IF NOT EXISTS rooms (
                name TEXT PRIMARY KEY,
                created_at TEXT NOT NULL,
                created_by TEXT NOT NULL
            );

            CREATE TABLE IF NOT EXISTS messages (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                room_name TEXT NOT NULL,
                username TEXT NOT NULL,
                content TEXT NOT NULL,
                timestamp TEXT NOT NULL,
                is_private INTEGER NOT NULL DEFAULT 0,
                to_username TEXT,
                FOREIGN KEY (room_name) REFERENCES rooms(name)
            );

            CREATE INDEX IF NOT EXISTS idx_messages_room ON messages(room_name);
            CREATE INDEX IF NOT EXISTS idx_messages_timestamp ON messages(timestamp);
        ";

        using var command = new SqliteCommand(createTables, connection);
        command.ExecuteNonQuery();

        // Create default room
        var roomExists = "SELECT COUNT(*) FROM rooms WHERE name = 'general'";
        using var checkCmd = new SqliteCommand(roomExists, connection);
        var count = Convert.ToInt32(checkCmd.ExecuteScalar());

        if (count == 0)
        {
            var insertRoom = "INSERT INTO rooms (name, created_at, created_by) VALUES ('general', @created, 'system')";
            using var insertCmd = new SqliteCommand(insertRoom, connection);
            insertCmd.Parameters.AddWithValue("@created", DateTime.UtcNow.ToString("o"));
            insertCmd.ExecuteNonQuery();
        }
    }

    public void SaveMessage(ChatMessage message)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();

        var query = @"
            INSERT INTO messages (room_name, username, content, timestamp, is_private, to_username)
            VALUES (@room, @username, @content, @timestamp, @private, @to)
        ";

        using var command = new SqliteCommand(query, connection);
        command.Parameters.AddWithValue("@room", message.RoomName);
        command.Parameters.AddWithValue("@username", message.Username);
        command.Parameters.AddWithValue("@content", message.Content);
        command.Parameters.AddWithValue("@timestamp", message.Timestamp.ToString("o"));
        command.Parameters.AddWithValue("@private", message.IsPrivate ? 1 : 0);
        command.Parameters.AddWithValue("@to", (object?)message.ToUsername ?? DBNull.Value);
        command.ExecuteNonQuery();
    }

    public List<ChatMessage> GetRoomHistory(string roomName, int limit = 50)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();

        var query = @"
            SELECT id, room_name, username, content, timestamp, is_private, to_username
            FROM messages
            WHERE room_name = @room AND is_private = 0
            ORDER BY timestamp DESC
            LIMIT @limit
        ";

        using var command = new SqliteCommand(query, connection);
        command.Parameters.AddWithValue("@room", roomName);
        command.Parameters.AddWithValue("@limit", limit);

        using var reader = command.ExecuteReader();
        var messages = new List<ChatMessage>();

        while (reader.Read())
        {
            messages.Add(new ChatMessage
            {
                Id = reader.GetInt32(0),
                RoomName = reader.GetString(1),
                Username = reader.GetString(2),
                Content = reader.GetString(3),
                Timestamp = DateTime.Parse(reader.GetString(4)),
                IsPrivate = reader.GetInt32(5) == 1,
                ToUsername = reader.IsDBNull(6) ? null : reader.GetString(6)
            });
        }

        messages.Reverse();
        return messages;
    }

    public bool CreateRoom(string name, string createdBy)
    {
        try
        {
            using var connection = new SqliteConnection(_connectionString);
            connection.Open();

            var query = "INSERT INTO rooms (name, created_at, created_by) VALUES (@name, @created, @by)";
            using var command = new SqliteCommand(query, connection);
            command.Parameters.AddWithValue("@name", name);
            command.Parameters.AddWithValue("@created", DateTime.UtcNow.ToString("o"));
            command.Parameters.AddWithValue("@by", createdBy);
            command.ExecuteNonQuery();
            return true;
        }
        catch
        {
            return false;
        }
    }

    public List<ChatRoom> GetAllRooms()
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();

        var query = "SELECT name, created_at, created_by FROM rooms ORDER BY name";
        using var command = new SqliteCommand(query, connection);
        using var reader = command.ExecuteReader();

        var rooms = new List<ChatRoom>();
        while (reader.Read())
        {
            rooms.Add(new ChatRoom
            {
                Name = reader.GetString(0),
                CreatedAt = DateTime.Parse(reader.GetString(1)),
                CreatedBy = reader.GetString(2)
            });
        }
        return rooms;
    }

    public int GetRoomMessageCount(string roomName)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();

        var query = "SELECT COUNT(*) FROM messages WHERE room_name = @room";
        using var command = new SqliteCommand(query, connection);
        command.Parameters.AddWithValue("@room", roomName);
        return Convert.ToInt32(command.ExecuteScalar());
    }
}

// ==================== WebSocket Chat Server ====================
public class ChatServer
{
    private readonly HttpListener _httpListener;
    private readonly ConcurrentDictionary<string, ConnectedUser> _users;
    private readonly ChatDatabase _database;
    private bool _running;

    public ChatServer(string httpPrefix = "http://localhost:8080/")
    {
        _httpListener = new HttpListener();
        _httpListener.Prefixes.Add(httpPrefix);
        _users = new ConcurrentDictionary<string, ConnectedUser>();
        _database = new ChatDatabase();
    }

    public async Task StartAsync()
    {
        _httpListener.Start();
        _running = true;
        Console.WriteLine("Chat Server started on http://localhost:8080/");
        Console.WriteLine("Open http://localhost:8080/ in your browser");
        Console.WriteLine("Press Ctrl+C to stop...\n");

        while (_running)
        {
            try
            {
                var context = await _httpListener.GetContextAsync();
                _ = Task.Run(() => HandleRequestAsync(context));
            }
            catch (Exception ex) when (_running)
            {
                Console.WriteLine($"Error: {ex.Message}");
            }
        }
    }

    public void Stop()
    {
        _running = false;
        _httpListener.Stop();
        
        foreach (var user in _users.Values)
        {
            user.Socket.Abort();
        }
        _users.Clear();
    }

    private async Task HandleRequestAsync(HttpListenerContext context)
    {
        try
        {
            var request = context.Request;
            var response = context.Response;

            if (request.IsWebSocketRequest)
            {
                await HandleWebSocketAsync(context);
            }
            else if (request.Url?.AbsolutePath == "/")
            {
                await ServeClientHtml(response);
            }
            else if (request.Url?.AbsolutePath == "/api/rooms")
            {
                await HandleGetRooms(response);
            }
            else if (request.Url?.AbsolutePath == "/api/stats")
            {
                await HandleGetStats(response);
            }
            else
            {
                response.StatusCode = 404;
                response.Close();
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Request error: {ex.Message}");
            try
            {
                context.Response.StatusCode = 500;
                context.Response.Close();
            }
            catch { }
        }
    }

    private async Task HandleWebSocketAsync(HttpListenerContext context)
    {
        WebSocketContext wsContext;
        try
        {
            wsContext = await context.AcceptWebSocketAsync(null);
        }
        catch (Exception ex)
        {
            context.Response.StatusCode = 500;
            context.Response.Close();
            Console.WriteLine($"WebSocket error: {ex.Message}");
            return;
        }

        var socket = wsContext.WebSocket;
        var username = $"User{_users.Count + 1}";
        
        var user = new ConnectedUser
        {
            Socket = socket,
            Username = username,
            CurrentRoom = "general",
            ConnectedAt = DateTime.UtcNow
        };

        _users.TryAdd(username, user);
        Console.WriteLine($"[+] {username} connected");

        // Send welcome message
        await SendToUser(user, new
        {
            type = "welcome",
            username,
            room = user.CurrentRoom,
            history = _database.GetRoomHistory(user.CurrentRoom)
        });

        // Broadcast user joined
        await BroadcastToRoom(user.CurrentRoom, new
        {
            type = "user_joined",
            username,
            timestamp = DateTime.UtcNow,
            online_users = GetRoomUsers(user.CurrentRoom)
        }, username);

        await ReceiveMessagesAsync(user);
    }

    private async Task ReceiveMessagesAsync(ConnectedUser user)
    {
        var buffer = new byte[4096];

        try
        {
            while (user.Socket.State == WebSocketState.Open)
            {
                var result = await user.Socket.ReceiveAsync(new ArraySegment<byte>(buffer), CancellationToken.None);

                if (result.MessageType == WebSocketMessageType.Close)
                {
                    await user.Socket.CloseAsync(WebSocketCloseStatus.NormalClosure, "Closing", CancellationToken.None);
                    break;
                }

                if (result.MessageType == WebSocketMessageType.Text)
                {
                    var message = Encoding.UTF8.GetString(buffer, 0, result.Count);
                    await HandleMessage(user, message);
                }
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Error receiving from {user.Username}: {ex.Message}");
        }
        finally
        {
            await HandleDisconnect(user);
        }
    }

    private async Task HandleMessage(ConnectedUser user, string messageJson)
    {
        try
        {
            var data = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(messageJson);
            if (data == null) return;

            var type = data["type"].GetString();

            switch (type)
            {
                case "message":
                    await HandleChatMessage(user, data);
                    break;

                case "private_message":
                    await HandlePrivateMessage(user, data);
                    break;

                case "join_room":
                    await HandleJoinRoom(user, data);
                    break;

                case "create_room":
                    await HandleCreateRoom(user, data);
                    break;

                case "set_username":
                    await HandleSetUsername(user, data);
                    break;

                case "get_online_users":
                    await SendOnlineUsers(user);
                    break;
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Error handling message: {ex.Message}");
        }
    }

    private async Task HandleChatMessage(ConnectedUser user, Dictionary<string, JsonElement> data)
    {
        var content = data["content"].GetString();
        if (string.IsNullOrWhiteSpace(content)) return;

        var message = new ChatMessage
        {
            RoomName = user.CurrentRoom,
            Username = user.Username,
            Content = content,
            Timestamp = DateTime.UtcNow,
            IsPrivate = false
        };

        _database.SaveMessage(message);

        await BroadcastToRoom(user.CurrentRoom, new
        {
            type = "message",
            username = user.Username,
            content,
            timestamp = message.Timestamp,
            room = user.CurrentRoom
        });
    }

    private async Task HandlePrivateMessage(ConnectedUser user, Dictionary<string, JsonElement> data)
    {
        var toUsername = data["to"].GetString();
        var content = data["content"].GetString();

        if (string.IsNullOrWhiteSpace(content) || string.IsNullOrWhiteSpace(toUsername)) return;

        var message = new ChatMessage
        {
            RoomName = user.CurrentRoom,
            Username = user.Username,
            Content = content,
            Timestamp = DateTime.UtcNow,
            IsPrivate = true,
            ToUsername = toUsername
        };

        _database.SaveMessage(message);

        var messageData = new
        {
            type = "private_message",
            from = user.Username,
            to = toUsername,
            content,
            timestamp = message.Timestamp
        };

        // Send to sender
        await SendToUser(user, messageData);

        // Send to recipient
        if (_users.TryGetValue(toUsername, out var recipient))
        {
            await SendToUser(recipient, messageData);
        }
    }

    private async Task HandleJoinRoom(ConnectedUser user, Dictionary<string, JsonElement> data)
    {
        var roomName = data["room"].GetString();
        if (string.IsNullOrWhiteSpace(roomName)) return;

        var oldRoom = user.CurrentRoom;
        user.CurrentRoom = roomName;

        // Notify old room
        await BroadcastToRoom(oldRoom, new
        {
            type = "user_left",
            username = user.Username,
            timestamp = DateTime.UtcNow,
            online_users = GetRoomUsers(oldRoom)
        }, user.Username);

        // Send history to user
        await SendToUser(user, new
        {
            type = "room_joined",
            room = roomName,
            history = _database.GetRoomHistory(roomName)
        });

        // Notify new room
        await BroadcastToRoom(roomName, new
        {
            type = "user_joined",
            username = user.Username,
            timestamp = DateTime.UtcNow,
            online_users = GetRoomUsers(roomName)
        }, user.Username);

        Console.WriteLine($"[→] {user.Username} moved from {oldRoom} to {roomName}");
    }

    private async Task HandleCreateRoom(ConnectedUser user, Dictionary<string, JsonElement> data)
    {
        var roomName = data["room"].GetString();
        if (string.IsNullOrWhiteSpace(roomName)) return;

        var success = _database.CreateRoom(roomName, user.Username);

        await SendToUser(user, new
        {
            type = "room_created",
            room = roomName,
            success
        });

        if (success)
        {
            await BroadcastToAll(new
            {
                type = "room_list_updated",
                rooms = _database.GetAllRooms()
            });
            Console.WriteLine($"[+] Room '{roomName}' created by {user.Username}");
        }
    }

    private async Task HandleSetUsername(ConnectedUser user, Dictionary<string, JsonElement> data)
    {
        var newUsername = data["username"].GetString();
        if (string.IsNullOrWhiteSpace(newUsername) || _users.ContainsKey(newUsername)) return;

        var oldUsername = user.Username;
        _users.TryRemove(oldUsername, out _);
        user.Username = newUsername;
        _users.TryAdd(newUsername, user);

        await SendToUser(user, new
        {
            type = "username_changed",
            old_username = oldUsername,
            new_username = newUsername
        });

        await BroadcastToRoom(user.CurrentRoom, new
        {
            type = "user_renamed",
            old_username = oldUsername,
            new_username = newUsername,
            timestamp = DateTime.UtcNow
        });

        Console.WriteLine($"[↔] {oldUsername} renamed to {newUsername}");
    }

    private async Task SendOnlineUsers(ConnectedUser user)
    {
        await SendToUser(user, new
        {
            type = "online_users",
            users = GetRoomUsers(user.CurrentRoom),
            total = _users.Count
        });
    }

    private async Task HandleDisconnect(ConnectedUser user)
    {
        _users.TryRemove(user.Username, out _);

        await BroadcastToRoom(user.CurrentRoom, new
        {
            type = "user_left",
            username = user.Username,
            timestamp = DateTime.UtcNow,
            online_users = GetRoomUsers(user.CurrentRoom)
        });

        Console.WriteLine($"[-] {user.Username} disconnected");

        try
        {
            user.Socket.Dispose();
        }
        catch { }
    }

    private async Task BroadcastToRoom(string roomName, object data, string? excludeUsername = null)
    {
        var json = JsonSerializer.Serialize(data);
        var buffer = Encoding.UTF8.GetBytes(json);

        var tasks = _users.Values
            .Where(u => u.CurrentRoom == roomName && u.Username != excludeUsername)
            .Select(u => SendBytes(u.Socket, buffer));

        await Task.WhenAll(tasks);
    }

    private async Task BroadcastToAll(object data)
    {
        var json = JsonSerializer.Serialize(data);
        var buffer = Encoding.UTF8.GetBytes(json);

        var tasks = _users.Values.Select(u => SendBytes(u.Socket, buffer));
        await Task.WhenAll(tasks);
    }

    private async Task SendToUser(ConnectedUser user, object data)
    {
        var json = JsonSerializer.Serialize(data);
        var buffer = Encoding.UTF8.GetBytes(json);
        await SendBytes(user.Socket, buffer);
    }

    private async Task SendBytes(WebSocket socket, byte[] buffer)
    {
        if (socket.State == WebSocketState.Open)
        {
            try
            {
                await socket.SendAsync(new ArraySegment<byte>(buffer), WebSocketMessageType.Text, true, CancellationToken.None);
            }
            catch { }
        }
    }

    private List<string> GetRoomUsers(string roomName)
    {
        return _users.Values
            .Where(u => u.CurrentRoom == roomName)
            .Select(u => u.Username)
            .ToList();
    }

    private async Task ServeClientHtml(HttpListenerResponse response)
    {
        try
        {
            var html = await File.ReadAllTextAsync("client.html");
            var buffer = Encoding.UTF8.GetBytes(html);
            response.ContentType = "text/html";
            response.ContentLength64 = buffer.Length;
            await response.OutputStream.WriteAsync(buffer);
        }
        catch
        {
            response.StatusCode = 500;
        }
        finally
        {
            response.Close();
        }
    }

    private async Task HandleGetRooms(HttpListenerResponse response)
    {
        var rooms = _database.GetAllRooms();
        var json = JsonSerializer.Serialize(rooms);
        var buffer = Encoding.UTF8.GetBytes(json);
        
        response.ContentType = "application/json";
        response.ContentLength64 = buffer.Length;
        await response.OutputStream.WriteAsync(buffer);
        response.Close();
    }

    private async Task HandleGetStats(HttpListenerResponse response)
    {
        var stats = new
        {
            online_users = _users.Count,
            total_rooms = _database.GetAllRooms().Count,
            rooms = _database.GetAllRooms().Select(r => new
            {
                r.Name,
                message_count = _database.GetRoomMessageCount(r.Name),
                online_count = GetRoomUsers(r.Name).Count
            })
        };

        var json = JsonSerializer.Serialize(stats);
        var buffer = Encoding.UTF8.GetBytes(json);
        
        response.ContentType = "application/json";
        response.ContentLength64 = buffer.Length;
        await response.OutputStream.WriteAsync(buffer);
        response.Close();
    }
}

// ==================== Entry Point ====================
class Program
{
    static async Task Main(string[] args)
    {
        var server = new ChatServer();
        
        Console.CancelKeyPress += (sender, e) =>
        {
            e.Cancel = true;
            server.Stop();
        };

        await server.StartAsync();
    }
}
