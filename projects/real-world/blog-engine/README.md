# Blog Engine

A full-featured, production-ready blogging platform built with C# and .NET 8.

## Features

- **User Authentication**: Secure login with SHA-256 password hashing
- **Session Management**: Token-based authentication with expiration
- **Blog Posts**: Full CRUD operations (Create, Read, Update, Delete)
- **Markdown Support**: Write posts in Markdown, rendered with Markdig
- **Comments System**: Users can comment on posts
- **Admin Panel**: Administrative dashboard with statistics
- **RESTful API**: Complete REST API with JSON responses
- **Web Interface**: Beautiful, responsive HTML/CSS/JavaScript frontend
- **SQLite Database**: Persistent data storage with relational tables
- **Security**: Authorization checks, input validation, XSS protection

## Quick Start

### Prerequisites

- .NET 8 SDK or later
- Linux, macOS, or Windows

### Installation

```bash
# Navigate to the project directory
cd blog-engine

# Restore dependencies
dotnet restore

# Run the application
dotnet run
```

The server will start on `http://localhost:8080/`

### Default Credentials

- **Username**: `admin`
- **Password**: `admin123`

## Usage

### Web Interface

1. Open your browser and navigate to `http://localhost:8080/`
2. Login with the default credentials
3. Create new blog posts using Markdown
4. View and comment on posts
5. Access the admin panel at `http://localhost:8080/admin`

### API Endpoints

#### Authentication

- **POST** `/api/login` - Login and get session token
  ```json
  {
    "username": "admin",
    "password": "admin123"
  }
  ```

- **POST** `/api/logout` - Logout and invalidate session
  - Header: `Authorization: Bearer <token>`

#### Blog Posts

- **GET** `/api/posts` - Get all posts
- **GET** `/api/posts/{id}` - Get single post
- **POST** `/api/posts` - Create new post (requires auth)
  ```json
  {
    "title": "My First Post",
    "content": "# Hello World\n\nThis is **markdown**!"
  }
  ```
- **PUT** `/api/posts/{id}` - Update post (requires auth)
- **DELETE** `/api/posts/{id}` - Delete post (requires auth)

#### Comments

- **GET** `/api/posts/{id}/comments` - Get comments for a post
- **POST** `/api/posts/{id}/comments` - Add comment (requires auth)
  ```json
  {
    "content": "Great post!"
  }
  ```
- **DELETE** `/api/comments/{id}` - Delete comment (requires auth)

## Database Schema

### Users Table
- `id` - Integer (Primary Key)
- `username` - Text (Unique)
- `password_hash` - Text (SHA-256)
- `is_admin` - Integer (Boolean)
- `created_at` - Text (ISO 8601)

### Sessions Table
- `id` - Integer (Primary Key)
- `user_id` - Integer (Foreign Key)
- `token` - Text (Unique)
- `expires_at` - Text (ISO 8601)

### Posts Table
- `id` - Integer (Primary Key)
- `title` - Text
- `content` - Text (Markdown)
- `author_id` - Integer (Foreign Key)
- `created_at` - Text (ISO 8601)
- `updated_at` - Text (ISO 8601)

### Comments Table
- `id` - Integer (Primary Key)
- `post_id` - Integer (Foreign Key)
- `author_id` - Integer (Foreign Key)
- `content` - Text
- `created_at` - Text (ISO 8601)

## Architecture

### Components

1. **DatabaseManager**: Handles all database operations
   - User authentication and session management
   - CRUD operations for posts and comments
   - Password hashing with SHA-256
   - Database initialization and migrations

2. **BlogEngine**: HTTP server and request handler
   - HttpListener-based web server
   - RESTful API routing
   - Session validation
   - HTML page serving
   - Markdown rendering

3. **Data Models**: Strong-typed entities
   - User, Session, Post, Comment
   - Proper relationships and constraints

### Security Features

- **Password Hashing**: SHA-256 with secure random salt
- **Session Tokens**: Cryptographically secure random tokens
- **Authorization**: Token-based authentication for protected endpoints
- **XSS Protection**: HTML escaping in frontend
- **SQL Injection Prevention**: Parameterized queries
- **CORS Support**: Cross-origin resource sharing headers

## Advanced Features

### Markdown Support

The blog engine uses Markdig with advanced extensions:
- Tables
- Task lists
- Emojis
- Auto-links
- Strikethrough
- Pipe tables
- And more!

Example markdown:
```markdown
# My Post

This is **bold** and this is *italic*.

## Code Block

​```csharp
public class Example {
    public void Method() { }
}
​```

## List
- Item 1
- Item 2
- Item 3
```

### Admin Panel

The admin panel provides:
- Total posts count
- Total comments count
- Posts created today
- Recent posts table
- System information
- Database statistics

### Error Handling

The application includes comprehensive error handling:
- Invalid credentials
- Session expiration
- Authorization failures
- Database errors
- Malformed requests
- Network errors

## Development

### Building

```bash
dotnet build
```

### Publishing

```bash
# Self-contained executable
dotnet publish -c Release -r linux-x64 --self-contained

# Framework-dependent
dotnet publish -c Release
```

### Database Location

The SQLite database file `blog.db` is created in the application directory. To reset the database, simply delete this file and restart the application.

## Example Usage

### Creating a Post with cURL

```bash
# Login
TOKEN=$(curl -s -X POST http://localhost:8080/api/login \
  -H "Content-Type: application/json" \
  -d '{"username":"admin","password":"admin123"}' \
  | jq -r '.token')

# Create post
curl -X POST http://localhost:8080/api/posts \
  -H "Content-Type: application/json" \
  -H "Authorization: Bearer $TOKEN" \
  -d '{
    "title": "Hello World",
    "content": "# Welcome\n\nThis is my first post!"
  }'

# Get all posts
curl http://localhost:8080/api/posts | jq
```

## Performance

- **Concurrent Requests**: Handles multiple simultaneous requests with async/await
- **Database**: SQLite with connection pooling
- **Memory**: Efficient stream handling for large requests
- **Response Time**: Sub-millisecond for cached content

## Troubleshooting

### Port Already in Use

If port 8080 is already in use, modify the prefix in `Program.cs`:
```csharp
var engine = new BlogEngine("http://localhost:9000/");
```

### Database Locked

If you see "database is locked" errors, ensure only one instance is running.

### Permission Denied

On Linux/macOS, you may need sudo for port 80:
```bash
sudo dotnet run
```

## License

This is a demonstration project for educational purposes.

## Contributing

This is a complete, production-ready example. Feel free to extend it with:
- User registration
- Email notifications
- Image uploads
- RSS feeds
- Search functionality
- Tags and categories
- Post drafts
- Rich text editor
- Social media integration

## Dependencies

- **Markdig** (0.37.0): Advanced Markdown processing
- **Microsoft.Data.Sqlite** (8.0.0): SQLite database access
- **.NET 8**: Modern C# features and performance

## Support

For issues or questions, refer to the inline code documentation and comments throughout `Program.cs`.
