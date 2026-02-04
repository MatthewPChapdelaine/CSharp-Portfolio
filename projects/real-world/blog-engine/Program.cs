using System.Net;
using System.Text;
using System.Text.Json;
using System.Security.Cryptography;
using Microsoft.Data.Sqlite;
using Markdig;

// ==================== Database Models ====================
public class User
{
    public int Id { get; set; }
    public string Username { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public bool IsAdmin { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class Session
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public string Token { get; set; } = string.Empty;
    public DateTime ExpiresAt { get; set; }
}

public class Post
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public int AuthorId { get; set; }
    public string AuthorName { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public class Comment
{
    public int Id { get; set; }
    public int PostId { get; set; }
    public int AuthorId { get; set; }
    public string AuthorName { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
}

// ==================== Database Manager ====================
public class DatabaseManager
{
    private readonly string _connectionString;

    public DatabaseManager(string dbPath = "blog.db")
    {
        _connectionString = $"Data Source={dbPath}";
        InitializeDatabase();
    }

    private void InitializeDatabase()
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();

        var createTables = @"
            CREATE TABLE IF NOT EXISTS users (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                username TEXT UNIQUE NOT NULL,
                password_hash TEXT NOT NULL,
                is_admin INTEGER NOT NULL DEFAULT 0,
                created_at TEXT NOT NULL
            );

            CREATE TABLE IF NOT EXISTS sessions (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                user_id INTEGER NOT NULL,
                token TEXT UNIQUE NOT NULL,
                expires_at TEXT NOT NULL,
                FOREIGN KEY (user_id) REFERENCES users(id)
            );

            CREATE TABLE IF NOT EXISTS posts (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                title TEXT NOT NULL,
                content TEXT NOT NULL,
                author_id INTEGER NOT NULL,
                created_at TEXT NOT NULL,
                updated_at TEXT NOT NULL,
                FOREIGN KEY (author_id) REFERENCES users(id)
            );

            CREATE TABLE IF NOT EXISTS comments (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                post_id INTEGER NOT NULL,
                author_id INTEGER NOT NULL,
                content TEXT NOT NULL,
                created_at TEXT NOT NULL,
                FOREIGN KEY (post_id) REFERENCES posts(id),
                FOREIGN KEY (author_id) REFERENCES users(id)
            );
        ";

        using var command = new SqliteCommand(createTables, connection);
        command.ExecuteNonQuery();

        // Create default admin user
        var adminExists = "SELECT COUNT(*) FROM users WHERE username = 'admin'";
        using var checkCmd = new SqliteCommand(adminExists, connection);
        var count = Convert.ToInt32(checkCmd.ExecuteScalar());

        if (count == 0)
        {
            var passwordHash = HashPassword("admin123");
            var insertAdmin = @"
                INSERT INTO users (username, password_hash, is_admin, created_at)
                VALUES ('admin', @hash, 1, @created)
            ";
            using var insertCmd = new SqliteCommand(insertAdmin, connection);
            insertCmd.Parameters.AddWithValue("@hash", passwordHash);
            insertCmd.Parameters.AddWithValue("@created", DateTime.UtcNow.ToString("o"));
            insertCmd.ExecuteNonQuery();
        }
    }

    public SqliteConnection GetConnection()
    {
        var connection = new SqliteConnection(_connectionString);
        connection.Open();
        return connection;
    }

    public static string HashPassword(string password)
    {
        using var sha256 = SHA256.Create();
        var bytes = sha256.ComputeHash(Encoding.UTF8.GetBytes(password));
        return Convert.ToBase64String(bytes);
    }

    public User? AuthenticateUser(string username, string password)
    {
        using var connection = GetConnection();
        var query = "SELECT id, username, is_admin, created_at FROM users WHERE username = @username AND password_hash = @hash";
        using var command = new SqliteCommand(query, connection);
        command.Parameters.AddWithValue("@username", username);
        command.Parameters.AddWithValue("@hash", HashPassword(password));

        using var reader = command.ExecuteReader();
        if (reader.Read())
        {
            return new User
            {
                Id = reader.GetInt32(0),
                Username = reader.GetString(1),
                IsAdmin = reader.GetInt32(2) == 1,
                CreatedAt = DateTime.Parse(reader.GetString(3))
            };
        }
        return null;
    }

    public string CreateSession(int userId)
    {
        using var connection = GetConnection();
        var token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        var expiresAt = DateTime.UtcNow.AddDays(7);

        var query = "INSERT INTO sessions (user_id, token, expires_at) VALUES (@userId, @token, @expires)";
        using var command = new SqliteCommand(query, connection);
        command.Parameters.AddWithValue("@userId", userId);
        command.Parameters.AddWithValue("@token", token);
        command.Parameters.AddWithValue("@expires", expiresAt.ToString("o"));
        command.ExecuteNonQuery();

        return token;
    }

    public User? ValidateSession(string token)
    {
        using var connection = GetConnection();
        var query = @"
            SELECT u.id, u.username, u.is_admin, u.created_at
            FROM sessions s
            JOIN users u ON s.user_id = u.id
            WHERE s.token = @token AND s.expires_at > @now
        ";
        using var command = new SqliteCommand(query, connection);
        command.Parameters.AddWithValue("@token", token);
        command.Parameters.AddWithValue("@now", DateTime.UtcNow.ToString("o"));

        using var reader = command.ExecuteReader();
        if (reader.Read())
        {
            return new User
            {
                Id = reader.GetInt32(0),
                Username = reader.GetString(1),
                IsAdmin = reader.GetInt32(2) == 1,
                CreatedAt = DateTime.Parse(reader.GetString(3))
            };
        }
        return null;
    }

    public void DeleteSession(string token)
    {
        using var connection = GetConnection();
        var query = "DELETE FROM sessions WHERE token = @token";
        using var command = new SqliteCommand(query, connection);
        command.Parameters.AddWithValue("@token", token);
        command.ExecuteNonQuery();
    }

    public List<Post> GetAllPosts()
    {
        using var connection = GetConnection();
        var query = @"
            SELECT p.id, p.title, p.content, p.author_id, u.username, p.created_at, p.updated_at
            FROM posts p
            JOIN users u ON p.author_id = u.id
            ORDER BY p.created_at DESC
        ";
        using var command = new SqliteCommand(query, connection);
        using var reader = command.ExecuteReader();

        var posts = new List<Post>();
        while (reader.Read())
        {
            posts.Add(new Post
            {
                Id = reader.GetInt32(0),
                Title = reader.GetString(1),
                Content = reader.GetString(2),
                AuthorId = reader.GetInt32(3),
                AuthorName = reader.GetString(4),
                CreatedAt = DateTime.Parse(reader.GetString(5)),
                UpdatedAt = DateTime.Parse(reader.GetString(6))
            });
        }
        return posts;
    }

    public Post? GetPost(int id)
    {
        using var connection = GetConnection();
        var query = @"
            SELECT p.id, p.title, p.content, p.author_id, u.username, p.created_at, p.updated_at
            FROM posts p
            JOIN users u ON p.author_id = u.id
            WHERE p.id = @id
        ";
        using var command = new SqliteCommand(query, connection);
        command.Parameters.AddWithValue("@id", id);
        using var reader = command.ExecuteReader();

        if (reader.Read())
        {
            return new Post
            {
                Id = reader.GetInt32(0),
                Title = reader.GetString(1),
                Content = reader.GetString(2),
                AuthorId = reader.GetInt32(3),
                AuthorName = reader.GetString(4),
                CreatedAt = DateTime.Parse(reader.GetString(5)),
                UpdatedAt = DateTime.Parse(reader.GetString(6))
            };
        }
        return null;
    }

    public int CreatePost(string title, string content, int authorId)
    {
        using var connection = GetConnection();
        var now = DateTime.UtcNow.ToString("o");
        var query = @"
            INSERT INTO posts (title, content, author_id, created_at, updated_at)
            VALUES (@title, @content, @authorId, @now, @now);
            SELECT last_insert_rowid();
        ";
        using var command = new SqliteCommand(query, connection);
        command.Parameters.AddWithValue("@title", title);
        command.Parameters.AddWithValue("@content", content);
        command.Parameters.AddWithValue("@authorId", authorId);
        command.Parameters.AddWithValue("@now", now);
        return Convert.ToInt32(command.ExecuteScalar());
    }

    public bool UpdatePost(int id, string title, string content, int userId, bool isAdmin)
    {
        using var connection = GetConnection();
        var query = isAdmin
            ? "UPDATE posts SET title = @title, content = @content, updated_at = @now WHERE id = @id"
            : "UPDATE posts SET title = @title, content = @content, updated_at = @now WHERE id = @id AND author_id = @userId";

        using var command = new SqliteCommand(query, connection);
        command.Parameters.AddWithValue("@title", title);
        command.Parameters.AddWithValue("@content", content);
        command.Parameters.AddWithValue("@now", DateTime.UtcNow.ToString("o"));
        command.Parameters.AddWithValue("@id", id);
        if (!isAdmin)
            command.Parameters.AddWithValue("@userId", userId);

        return command.ExecuteNonQuery() > 0;
    }

    public bool DeletePost(int id, int userId, bool isAdmin)
    {
        using var connection = GetConnection();
        
        // Delete comments first
        var deleteComments = "DELETE FROM comments WHERE post_id = @id";
        using (var cmd = new SqliteCommand(deleteComments, connection))
        {
            cmd.Parameters.AddWithValue("@id", id);
            cmd.ExecuteNonQuery();
        }

        var query = isAdmin
            ? "DELETE FROM posts WHERE id = @id"
            : "DELETE FROM posts WHERE id = @id AND author_id = @userId";

        using var command = new SqliteCommand(query, connection);
        command.Parameters.AddWithValue("@id", id);
        if (!isAdmin)
            command.Parameters.AddWithValue("@userId", userId);

        return command.ExecuteNonQuery() > 0;
    }

    public List<Comment> GetComments(int postId)
    {
        using var connection = GetConnection();
        var query = @"
            SELECT c.id, c.post_id, c.author_id, u.username, c.content, c.created_at
            FROM comments c
            JOIN users u ON c.author_id = u.id
            WHERE c.post_id = @postId
            ORDER BY c.created_at ASC
        ";
        using var command = new SqliteCommand(query, connection);
        command.Parameters.AddWithValue("@postId", postId);
        using var reader = command.ExecuteReader();

        var comments = new List<Comment>();
        while (reader.Read())
        {
            comments.Add(new Comment
            {
                Id = reader.GetInt32(0),
                PostId = reader.GetInt32(1),
                AuthorId = reader.GetInt32(2),
                AuthorName = reader.GetString(3),
                Content = reader.GetString(4),
                CreatedAt = DateTime.Parse(reader.GetString(5))
            });
        }
        return comments;
    }

    public int CreateComment(int postId, string content, int authorId)
    {
        using var connection = GetConnection();
        var query = @"
            INSERT INTO comments (post_id, author_id, content, created_at)
            VALUES (@postId, @authorId, @content, @now);
            SELECT last_insert_rowid();
        ";
        using var command = new SqliteCommand(query, connection);
        command.Parameters.AddWithValue("@postId", postId);
        command.Parameters.AddWithValue("@authorId", authorId);
        command.Parameters.AddWithValue("@content", content);
        command.Parameters.AddWithValue("@now", DateTime.UtcNow.ToString("o"));
        return Convert.ToInt32(command.ExecuteScalar());
    }

    public bool DeleteComment(int id, int userId, bool isAdmin)
    {
        using var connection = GetConnection();
        var query = isAdmin
            ? "DELETE FROM comments WHERE id = @id"
            : "DELETE FROM comments WHERE id = @id AND author_id = @userId";

        using var command = new SqliteCommand(query, connection);
        command.Parameters.AddWithValue("@id", id);
        if (!isAdmin)
            command.Parameters.AddWithValue("@userId", userId);

        return command.ExecuteNonQuery() > 0;
    }
}

// ==================== Blog Engine Server ====================
public class BlogEngine
{
    private readonly HttpListener _listener;
    private readonly DatabaseManager _db;
    private readonly MarkdownPipeline _markdownPipeline;
    private bool _running;

    public BlogEngine(string prefix = "http://localhost:8080/")
    {
        _listener = new HttpListener();
        _listener.Prefixes.Add(prefix);
        _db = new DatabaseManager();
        _markdownPipeline = new MarkdownPipelineBuilder().UseAdvancedExtensions().Build();
    }

    public async Task StartAsync()
    {
        _listener.Start();
        _running = true;
        Console.WriteLine("Blog Engine started on http://localhost:8080/");
        Console.WriteLine("Default credentials: admin / admin123");
        Console.WriteLine("Press Ctrl+C to stop...\n");

        while (_running)
        {
            try
            {
                var context = await _listener.GetContextAsync();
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
        _listener.Stop();
    }

    private async Task HandleRequestAsync(HttpListenerContext context)
    {
        try
        {
            var request = context.Request;
            var response = context.Response;
            var path = request.Url?.AbsolutePath ?? "/";
            var method = request.HttpMethod;

            Console.WriteLine($"{method} {path}");

            // CORS headers
            response.Headers.Add("Access-Control-Allow-Origin", "*");
            response.Headers.Add("Access-Control-Allow-Methods", "GET, POST, PUT, DELETE, OPTIONS");
            response.Headers.Add("Access-Control-Allow-Headers", "Content-Type, Authorization");

            if (method == "OPTIONS")
            {
                response.StatusCode = 204;
                response.Close();
                return;
            }

            // Route handling
            if (path == "/" && method == "GET")
            {
                await ServeHomePage(response);
            }
            else if (path == "/admin" && method == "GET")
            {
                await ServeAdminPanel(response, request);
            }
            else if (path == "/api/login" && method == "POST")
            {
                await HandleLogin(request, response);
            }
            else if (path == "/api/logout" && method == "POST")
            {
                await HandleLogout(request, response);
            }
            else if (path == "/api/posts" && method == "GET")
            {
                await HandleGetPosts(response);
            }
            else if (path == "/api/posts" && method == "POST")
            {
                await HandleCreatePost(request, response);
            }
            else if (path.StartsWith("/api/posts/") && method == "GET")
            {
                await HandleGetPost(path, response);
            }
            else if (path.StartsWith("/api/posts/") && method == "PUT")
            {
                await HandleUpdatePost(path, request, response);
            }
            else if (path.StartsWith("/api/posts/") && method == "DELETE")
            {
                await HandleDeletePost(path, request, response);
            }
            else if (path.StartsWith("/api/posts/") && path.EndsWith("/comments") && method == "GET")
            {
                await HandleGetComments(path, response);
            }
            else if (path.StartsWith("/api/posts/") && path.EndsWith("/comments") && method == "POST")
            {
                await HandleCreateComment(path, request, response);
            }
            else if (path.StartsWith("/api/comments/") && method == "DELETE")
            {
                await HandleDeleteComment(path, request, response);
            }
            else
            {
                response.StatusCode = 404;
                await WriteResponse(response, "Not Found");
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Error handling request: {ex.Message}");
            try
            {
                context.Response.StatusCode = 500;
                await WriteResponse(context.Response, $"Internal Server Error: {ex.Message}");
            }
            catch { }
        }
    }

    private async Task ServeHomePage(HttpListenerResponse response)
    {
        var html = @"<!DOCTYPE html>
<html>
<head>
    <meta charset='UTF-8'>
    <title>Blog Engine</title>
    <style>
        * { margin: 0; padding: 0; box-sizing: border-box; }
        body { font-family: 'Segoe UI', Tahoma, Geneva, Verdana, sans-serif; background: #f5f5f5; }
        .container { max-width: 900px; margin: 0 auto; padding: 20px; }
        .header { background: linear-gradient(135deg, #667eea 0%, #764ba2 100%); color: white; padding: 40px 20px; text-align: center; border-radius: 10px; margin-bottom: 30px; }
        .header h1 { font-size: 48px; margin-bottom: 10px; }
        .auth-section { background: white; padding: 20px; border-radius: 8px; margin-bottom: 20px; box-shadow: 0 2px 4px rgba(0,0,0,0.1); }
        .auth-section input { padding: 10px; margin: 5px; border: 1px solid #ddd; border-radius: 4px; width: 200px; }
        .auth-section button { padding: 10px 20px; margin: 5px; border: none; border-radius: 4px; cursor: pointer; background: #667eea; color: white; font-weight: bold; }
        .auth-section button:hover { background: #5568d3; }
        .new-post { background: white; padding: 20px; border-radius: 8px; margin-bottom: 20px; box-shadow: 0 2px 4px rgba(0,0,0,0.1); }
        .new-post input, .new-post textarea { width: 100%; padding: 10px; margin: 10px 0; border: 1px solid #ddd; border-radius: 4px; }
        .new-post textarea { min-height: 150px; font-family: monospace; }
        .new-post button { padding: 10px 20px; background: #764ba2; color: white; border: none; border-radius: 4px; cursor: pointer; font-weight: bold; }
        .new-post button:hover { background: #653a8a; }
        .post { background: white; padding: 30px; margin-bottom: 20px; border-radius: 8px; box-shadow: 0 2px 4px rgba(0,0,0,0.1); }
        .post h2 { color: #333; margin-bottom: 10px; }
        .post-meta { color: #666; font-size: 14px; margin-bottom: 15px; }
        .post-content { line-height: 1.6; color: #444; }
        .post-content code { background: #f4f4f4; padding: 2px 6px; border-radius: 3px; }
        .post-content pre { background: #f4f4f4; padding: 15px; border-radius: 5px; overflow-x: auto; }
        .comments { margin-top: 20px; padding-top: 20px; border-top: 2px solid #f0f0f0; }
        .comment { background: #f9f9f9; padding: 15px; margin: 10px 0; border-radius: 5px; }
        .comment-meta { font-size: 13px; color: #666; margin-bottom: 8px; }
        .comment-form textarea { width: 100%; padding: 10px; border: 1px solid #ddd; border-radius: 4px; margin: 10px 0; }
        .comment-form button { padding: 8px 16px; background: #667eea; color: white; border: none; border-radius: 4px; cursor: pointer; }
        .hidden { display: none; }
        .btn-delete { background: #e74c3c; color: white; padding: 5px 10px; border: none; border-radius: 4px; cursor: pointer; margin-left: 10px; }
        .admin-link { color: white; text-decoration: none; padding: 10px 20px; background: rgba(255,255,255,0.2); border-radius: 4px; display: inline-block; margin-top: 10px; }
        .admin-link:hover { background: rgba(255,255,255,0.3); }
    </style>
</head>
<body>
    <div class='container'>
        <div class='header'>
            <h1>📝 Blog Engine</h1>
            <p>A production-ready blogging platform with authentication, markdown support, and comments</p>
            <a href='/admin' class='admin-link'>🔧 Admin Panel</a>
        </div>

        <div class='auth-section' id='authSection'>
            <div id='loginForm'>
                <input type='text' id='username' placeholder='Username'>
                <input type='password' id='password' placeholder='Password'>
                <button onclick='login()'>Login</button>
                <span id='authMessage'></span>
            </div>
            <div id='loggedIn' class='hidden'>
                <span>Logged in as: <strong id='currentUser'></strong></span>
                <button onclick='logout()'>Logout</button>
            </div>
        </div>

        <div class='new-post hidden' id='newPostSection'>
            <h3>Create New Post</h3>
            <input type='text' id='postTitle' placeholder='Post Title'>
            <textarea id='postContent' placeholder='Write your post in Markdown...'></textarea>
            <button onclick='createPost()'>Publish Post</button>
        </div>

        <div id='posts'></div>
    </div>

    <script>
        let token = localStorage.getItem('token');
        let currentUser = localStorage.getItem('username');

        function updateAuthUI() {
            if (token) {
                document.getElementById('loginForm').classList.add('hidden');
                document.getElementById('loggedIn').classList.remove('hidden');
                document.getElementById('newPostSection').classList.remove('hidden');
                document.getElementById('currentUser').textContent = currentUser;
            } else {
                document.getElementById('loginForm').classList.remove('hidden');
                document.getElementById('loggedIn').classList.add('hidden');
                document.getElementById('newPostSection').classList.add('hidden');
            }
        }

        async function login() {
            const username = document.getElementById('username').value;
            const password = document.getElementById('password').value;
            
            const res = await fetch('/api/login', {
                method: 'POST',
                headers: { 'Content-Type': 'application/json' },
                body: JSON.stringify({ username, password })
            });

            if (res.ok) {
                const data = await res.json();
                token = data.token;
                currentUser = username;
                localStorage.setItem('token', token);
                localStorage.setItem('username', username);
                updateAuthUI();
                loadPosts();
            } else {
                document.getElementById('authMessage').textContent = ' ❌ Login failed';
            }
        }

        async function logout() {
            await fetch('/api/logout', {
                method: 'POST',
                headers: { 'Authorization': 'Bearer ' + token }
            });
            token = null;
            currentUser = null;
            localStorage.removeItem('token');
            localStorage.removeItem('username');
            updateAuthUI();
            loadPosts();
        }

        async function createPost() {
            const title = document.getElementById('postTitle').value;
            const content = document.getElementById('postContent').value;

            const res = await fetch('/api/posts', {
                method: 'POST',
                headers: { 
                    'Content-Type': 'application/json',
                    'Authorization': 'Bearer ' + token
                },
                body: JSON.stringify({ title, content })
            });

            if (res.ok) {
                document.getElementById('postTitle').value = '';
                document.getElementById('postContent').value = '';
                loadPosts();
            }
        }

        async function loadPosts() {
            const res = await fetch('/api/posts');
            const posts = await res.json();
            
            const postsDiv = document.getElementById('posts');
            postsDiv.innerHTML = '';

            for (const post of posts) {
                const commentsRes = await fetch(`/api/posts/${post.id}/comments`);
                const comments = await commentsRes.json();

                const postDiv = document.createElement('div');
                postDiv.className = 'post';
                postDiv.innerHTML = `
                    <h2>${escapeHtml(post.title)}</h2>
                    <div class='post-meta'>
                        By ${escapeHtml(post.authorName)} on ${new Date(post.createdAt).toLocaleString()}
                        ${token ? `<button class='btn-delete' onclick='deletePost(${post.id})'>Delete</button>` : ''}
                    </div>
                    <div class='post-content'>${post.contentHtml}</div>
                    <div class='comments'>
                        <h4>💬 Comments (${comments.length})</h4>
                        ${comments.map(c => `
                            <div class='comment'>
                                <div class='comment-meta'>
                                    ${escapeHtml(c.authorName)} • ${new Date(c.createdAt).toLocaleString()}
                                    ${token ? `<button class='btn-delete' onclick='deleteComment(${c.id})'>Delete</button>` : ''}
                                </div>
                                <div>${escapeHtml(c.content)}</div>
                            </div>
                        `).join('')}
                        ${token ? `
                            <div class='comment-form'>
                                <textarea id='comment-${post.id}' placeholder='Add a comment...'></textarea>
                                <button onclick='addComment(${post.id})'>Post Comment</button>
                            </div>
                        ` : '<p style="color: #666; margin-top: 10px;">Login to comment</p>'}
                    </div>
                `;
                postsDiv.appendChild(postDiv);
            }
        }

        async function addComment(postId) {
            const content = document.getElementById(`comment-${postId}`).value;
            
            const res = await fetch(`/api/posts/${postId}/comments`, {
                method: 'POST',
                headers: {
                    'Content-Type': 'application/json',
                    'Authorization': 'Bearer ' + token
                },
                body: JSON.stringify({ content })
            });

            if (res.ok) {
                loadPosts();
            }
        }

        async function deletePost(postId) {
            if (!confirm('Delete this post?')) return;
            
            await fetch(`/api/posts/${postId}`, {
                method: 'DELETE',
                headers: { 'Authorization': 'Bearer ' + token }
            });
            loadPosts();
        }

        async function deleteComment(commentId) {
            if (!confirm('Delete this comment?')) return;
            
            await fetch(`/api/comments/${commentId}`, {
                method: 'DELETE',
                headers: { 'Authorization': 'Bearer ' + token }
            });
            loadPosts();
        }

        function escapeHtml(text) {
            const div = document.createElement('div');
            div.textContent = text;
            return div.innerHTML;
        }

        updateAuthUI();
        loadPosts();
    </script>
</body>
</html>";

        response.ContentType = "text/html";
        await WriteResponse(response, html);
    }

    private async Task ServeAdminPanel(HttpListenerResponse response, HttpListenerRequest request)
    {
        var html = @"<!DOCTYPE html>
<html>
<head>
    <meta charset='UTF-8'>
    <title>Admin Panel - Blog Engine</title>
    <style>
        * { margin: 0; padding: 0; box-sizing: border-box; }
        body { font-family: 'Segoe UI', Tahoma, Geneva, Verdana, sans-serif; background: #f5f5f5; }
        .container { max-width: 1200px; margin: 0 auto; padding: 20px; }
        .header { background: linear-gradient(135deg, #e74c3c 0%, #c0392b 100%); color: white; padding: 40px 20px; text-align: center; border-radius: 10px; margin-bottom: 30px; }
        .stats { display: grid; grid-template-columns: repeat(auto-fit, minmax(250px, 1fr)); gap: 20px; margin-bottom: 30px; }
        .stat-card { background: white; padding: 30px; border-radius: 8px; box-shadow: 0 2px 4px rgba(0,0,0,0.1); text-align: center; }
        .stat-card h3 { color: #666; font-size: 14px; margin-bottom: 10px; text-transform: uppercase; }
        .stat-card .number { font-size: 48px; font-weight: bold; color: #667eea; }
        .section { background: white; padding: 30px; border-radius: 8px; margin-bottom: 20px; box-shadow: 0 2px 4px rgba(0,0,0,0.1); }
        .section h2 { margin-bottom: 20px; color: #333; }
        table { width: 100%; border-collapse: collapse; }
        th, td { padding: 12px; text-align: left; border-bottom: 1px solid #eee; }
        th { background: #f8f9fa; font-weight: 600; color: #666; }
        .btn { padding: 6px 12px; border: none; border-radius: 4px; cursor: pointer; font-size: 12px; }
        .btn-danger { background: #e74c3c; color: white; }
        .btn-primary { background: #667eea; color: white; }
        .back-link { color: white; text-decoration: none; padding: 10px 20px; background: rgba(255,255,255,0.2); border-radius: 4px; display: inline-block; margin-top: 10px; }
    </style>
</head>
<body>
    <div class='container'>
        <div class='header'>
            <h1>🔧 Admin Panel</h1>
            <p>Blog Engine Administration Dashboard</p>
            <a href='/' class='back-link'>← Back to Blog</a>
        </div>

        <div class='stats' id='stats'>
            <div class='stat-card'>
                <h3>Total Posts</h3>
                <div class='number' id='totalPosts'>0</div>
            </div>
            <div class='stat-card'>
                <h3>Total Comments</h3>
                <div class='number' id='totalComments'>0</div>
            </div>
            <div class='stat-card'>
                <h3>Active Today</h3>
                <div class='number' id='activeToday'>0</div>
            </div>
        </div>

        <div class='section'>
            <h2>Recent Posts</h2>
            <div id='postsList'></div>
        </div>

        <div class='section'>
            <h2>System Information</h2>
            <table>
                <tr><th>Property</th><th>Value</th></tr>
                <tr><td>Server Status</td><td>✅ Running</td></tr>
                <tr><td>Database</td><td>SQLite (blog.db)</td></tr>
                <tr><td>Port</td><td>8080</td></tr>
                <tr><td>Authentication</td><td>SHA-256 Session Tokens</td></tr>
                <tr><td>Markdown Engine</td><td>Markdig</td></tr>
            </table>
        </div>
    </div>

    <script>
        async function loadStats() {
            const res = await fetch('/api/posts');
            const posts = await res.json();
            
            let totalComments = 0;
            let activeToday = 0;
            const today = new Date().toDateString();

            for (const post of posts) {
                const commentsRes = await fetch(`/api/posts/${post.id}/comments`);
                const comments = await commentsRes.json();
                totalComments += comments.length;

                if (new Date(post.createdAt).toDateString() === today) {
                    activeToday++;
                }
            }

            document.getElementById('totalPosts').textContent = posts.length;
            document.getElementById('totalComments').textContent = totalComments;
            document.getElementById('activeToday').textContent = activeToday;

            const postsList = document.getElementById('postsList');
            postsList.innerHTML = `
                <table>
                    <thead>
                        <tr>
                            <th>ID</th>
                            <th>Title</th>
                            <th>Author</th>
                            <th>Created</th>
                            <th>Comments</th>
                        </tr>
                    </thead>
                    <tbody>
                        ${posts.slice(0, 10).map(p => `
                            <tr>
                                <td>${p.id}</td>
                                <td>${escapeHtml(p.title)}</td>
                                <td>${escapeHtml(p.authorName)}</td>
                                <td>${new Date(p.createdAt).toLocaleString()}</td>
                                <td id='comments-${p.id}'>Loading...</td>
                            </tr>
                        `).join('')}
                    </tbody>
                </table>
            `;

            for (const post of posts.slice(0, 10)) {
                const commentsRes = await fetch(`/api/posts/${post.id}/comments`);
                const comments = await commentsRes.json();
                document.getElementById(`comments-${post.id}`).textContent = comments.length;
            }
        }

        function escapeHtml(text) {
            const div = document.createElement('div');
            div.textContent = text;
            return div.innerHTML;
        }

        loadStats();
    </script>
</body>
</html>";

        response.ContentType = "text/html";
        await WriteResponse(response, html);
    }

    private async Task HandleLogin(HttpListenerRequest request, HttpListenerResponse response)
    {
        var body = await ReadRequestBody(request);
        var data = JsonSerializer.Deserialize<Dictionary<string, string>>(body);

        if (data != null && data.TryGetValue("username", out var username) && data.TryGetValue("password", out var password))
        {
            var user = _db.AuthenticateUser(username, password);
            if (user != null)
            {
                var token = _db.CreateSession(user.Id);
                var result = new { token, username = user.Username, isAdmin = user.IsAdmin };
                response.StatusCode = 200;
                await WriteJsonResponse(response, result);
                return;
            }
        }

        response.StatusCode = 401;
        await WriteJsonResponse(response, new { error = "Invalid credentials" });
    }

    private async Task HandleLogout(HttpListenerRequest request, HttpListenerResponse response)
    {
        var token = GetAuthToken(request);
        if (token != null)
        {
            _db.DeleteSession(token);
        }

        response.StatusCode = 200;
        await WriteJsonResponse(response, new { message = "Logged out" });
    }

    private async Task HandleGetPosts(HttpListenerResponse response)
    {
        var posts = _db.GetAllPosts();
        var postsWithHtml = posts.Select(p => new
        {
            p.Id,
            p.Title,
            Content = p.Content,
            ContentHtml = Markdown.ToHtml(p.Content, _markdownPipeline),
            p.AuthorId,
            p.AuthorName,
            p.CreatedAt,
            p.UpdatedAt
        });

        response.StatusCode = 200;
        await WriteJsonResponse(response, postsWithHtml);
    }

    private async Task HandleGetPost(string path, HttpListenerResponse response)
    {
        if (int.TryParse(path.Split('/')[3], out var id))
        {
            var post = _db.GetPost(id);
            if (post != null)
            {
                var postWithHtml = new
                {
                    post.Id,
                    post.Title,
                    Content = post.Content,
                    ContentHtml = Markdown.ToHtml(post.Content, _markdownPipeline),
                    post.AuthorId,
                    post.AuthorName,
                    post.CreatedAt,
                    post.UpdatedAt
                };

                response.StatusCode = 200;
                await WriteJsonResponse(response, postWithHtml);
                return;
            }
        }

        response.StatusCode = 404;
        await WriteJsonResponse(response, new { error = "Post not found" });
    }

    private async Task HandleCreatePost(HttpListenerRequest request, HttpListenerResponse response)
    {
        var token = GetAuthToken(request);
        if (token == null)
        {
            response.StatusCode = 401;
            await WriteJsonResponse(response, new { error = "Unauthorized" });
            return;
        }

        var user = _db.ValidateSession(token);
        if (user == null)
        {
            response.StatusCode = 401;
            await WriteJsonResponse(response, new { error = "Invalid session" });
            return;
        }

        var body = await ReadRequestBody(request);
        var data = JsonSerializer.Deserialize<Dictionary<string, string>>(body);

        if (data != null && data.TryGetValue("title", out var title) && data.TryGetValue("content", out var content))
        {
            var postId = _db.CreatePost(title, content, user.Id);
            response.StatusCode = 201;
            await WriteJsonResponse(response, new { id = postId, message = "Post created" });
            return;
        }

        response.StatusCode = 400;
        await WriteJsonResponse(response, new { error = "Missing title or content" });
    }

    private async Task HandleUpdatePost(string path, HttpListenerRequest request, HttpListenerResponse response)
    {
        var token = GetAuthToken(request);
        if (token == null)
        {
            response.StatusCode = 401;
            await WriteJsonResponse(response, new { error = "Unauthorized" });
            return;
        }

        var user = _db.ValidateSession(token);
        if (user == null)
        {
            response.StatusCode = 401;
            await WriteJsonResponse(response, new { error = "Invalid session" });
            return;
        }

        if (int.TryParse(path.Split('/')[3], out var id))
        {
            var body = await ReadRequestBody(request);
            var data = JsonSerializer.Deserialize<Dictionary<string, string>>(body);

            if (data != null && data.TryGetValue("title", out var title) && data.TryGetValue("content", out var content))
            {
                var success = _db.UpdatePost(id, title, content, user.Id, user.IsAdmin);
                if (success)
                {
                    response.StatusCode = 200;
                    await WriteJsonResponse(response, new { message = "Post updated" });
                    return;
                }
            }
        }

        response.StatusCode = 400;
        await WriteJsonResponse(response, new { error = "Failed to update post" });
    }

    private async Task HandleDeletePost(string path, HttpListenerRequest request, HttpListenerResponse response)
    {
        var token = GetAuthToken(request);
        if (token == null)
        {
            response.StatusCode = 401;
            await WriteJsonResponse(response, new { error = "Unauthorized" });
            return;
        }

        var user = _db.ValidateSession(token);
        if (user == null)
        {
            response.StatusCode = 401;
            await WriteJsonResponse(response, new { error = "Invalid session" });
            return;
        }

        if (int.TryParse(path.Split('/')[3], out var id))
        {
            var success = _db.DeletePost(id, user.Id, user.IsAdmin);
            if (success)
            {
                response.StatusCode = 200;
                await WriteJsonResponse(response, new { message = "Post deleted" });
                return;
            }
        }

        response.StatusCode = 400;
        await WriteJsonResponse(response, new { error = "Failed to delete post" });
    }

    private async Task HandleGetComments(string path, HttpListenerResponse response)
    {
        var parts = path.Split('/');
        if (int.TryParse(parts[3], out var postId))
        {
            var comments = _db.GetComments(postId);
            response.StatusCode = 200;
            await WriteJsonResponse(response, comments);
            return;
        }

        response.StatusCode = 400;
        await WriteJsonResponse(response, new { error = "Invalid post ID" });
    }

    private async Task HandleCreateComment(string path, HttpListenerRequest request, HttpListenerResponse response)
    {
        var token = GetAuthToken(request);
        if (token == null)
        {
            response.StatusCode = 401;
            await WriteJsonResponse(response, new { error = "Unauthorized" });
            return;
        }

        var user = _db.ValidateSession(token);
        if (user == null)
        {
            response.StatusCode = 401;
            await WriteJsonResponse(response, new { error = "Invalid session" });
            return;
        }

        var parts = path.Split('/');
        if (int.TryParse(parts[3], out var postId))
        {
            var body = await ReadRequestBody(request);
            var data = JsonSerializer.Deserialize<Dictionary<string, string>>(body);

            if (data != null && data.TryGetValue("content", out var content))
            {
                var commentId = _db.CreateComment(postId, content, user.Id);
                response.StatusCode = 201;
                await WriteJsonResponse(response, new { id = commentId, message = "Comment created" });
                return;
            }
        }

        response.StatusCode = 400;
        await WriteJsonResponse(response, new { error = "Failed to create comment" });
    }

    private async Task HandleDeleteComment(string path, HttpListenerRequest request, HttpListenerResponse response)
    {
        var token = GetAuthToken(request);
        if (token == null)
        {
            response.StatusCode = 401;
            await WriteJsonResponse(response, new { error = "Unauthorized" });
            return;
        }

        var user = _db.ValidateSession(token);
        if (user == null)
        {
            response.StatusCode = 401;
            await WriteJsonResponse(response, new { error = "Invalid session" });
            return;
        }

        if (int.TryParse(path.Split('/')[3], out var id))
        {
            var success = _db.DeleteComment(id, user.Id, user.IsAdmin);
            if (success)
            {
                response.StatusCode = 200;
                await WriteJsonResponse(response, new { message = "Comment deleted" });
                return;
            }
        }

        response.StatusCode = 400;
        await WriteJsonResponse(response, new { error = "Failed to delete comment" });
    }

    private string? GetAuthToken(HttpListenerRequest request)
    {
        var authHeader = request.Headers["Authorization"];
        if (authHeader?.StartsWith("Bearer ") == true)
        {
            return authHeader.Substring(7);
        }
        return null;
    }

    private async Task<string> ReadRequestBody(HttpListenerRequest request)
    {
        using var reader = new StreamReader(request.InputStream, request.ContentEncoding);
        return await reader.ReadToEndAsync();
    }

    private async Task WriteResponse(HttpListenerResponse response, string content)
    {
        var buffer = Encoding.UTF8.GetBytes(content);
        response.ContentLength64 = buffer.Length;
        await response.OutputStream.WriteAsync(buffer);
        response.Close();
    }

    private async Task WriteJsonResponse(HttpListenerResponse response, object data)
    {
        response.ContentType = "application/json";
        var json = JsonSerializer.Serialize(data);
        await WriteResponse(response, json);
    }
}

// ==================== Entry Point ====================
class Program
{
    static async Task Main(string[] args)
    {
        var engine = new BlogEngine();
        
        Console.CancelKeyPress += (sender, e) =>
        {
            e.Cancel = true;
            engine.Stop();
        };

        await engine.StartAsync();
    }
}
