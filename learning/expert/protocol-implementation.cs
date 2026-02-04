// WebSocket Protocol Implementation - Server and Client
// Features: Frame parsing/encoding, connection management, demo chat application

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace WebSocketProtocol
{
    // ===== WEBSOCKET FRAME =====
    public enum OpCode : byte
    {
        Continuation = 0x0,
        Text = 0x1,
        Binary = 0x2,
        Close = 0x8,
        Ping = 0x9,
        Pong = 0xA
    }

    public class WebSocketFrame
    {
        public bool Fin { get; set; }
        public OpCode OpCode { get; set; }
        public bool Masked { get; set; }
        public byte[] Payload { get; set; }

        public static WebSocketFrame ParseFrame(Stream stream)
        {
            var frame = new WebSocketFrame();
            
            // Read first byte
            int byte1 = stream.ReadByte();
            if (byte1 == -1) return null;
            
            frame.Fin = (byte1 & 0x80) != 0;
            frame.OpCode = (OpCode)(byte1 & 0x0F);
            
            // Read second byte
            int byte2 = stream.ReadByte();
            if (byte2 == -1) return null;
            
            frame.Masked = (byte2 & 0x80) != 0;
            long payloadLength = byte2 & 0x7F;
            
            // Extended payload length
            if (payloadLength == 126)
            {
                byte[] lengthBytes = new byte[2];
                stream.Read(lengthBytes, 0, 2);
                if (BitConverter.IsLittleEndian)
                    Array.Reverse(lengthBytes);
                payloadLength = BitConverter.ToUInt16(lengthBytes, 0);
            }
            else if (payloadLength == 127)
            {
                byte[] lengthBytes = new byte[8];
                stream.Read(lengthBytes, 0, 8);
                if (BitConverter.IsLittleEndian)
                    Array.Reverse(lengthBytes);
                payloadLength = (long)BitConverter.ToUInt64(lengthBytes, 0);
            }
            
            // Masking key
            byte[] maskingKey = null;
            if (frame.Masked)
            {
                maskingKey = new byte[4];
                stream.Read(maskingKey, 0, 4);
            }
            
            // Payload
            frame.Payload = new byte[payloadLength];
            int totalRead = 0;
            while (totalRead < payloadLength)
            {
                int read = stream.Read(frame.Payload, totalRead, (int)(payloadLength - totalRead));
                if (read == 0) break;
                totalRead += read;
            }
            
            // Unmask payload
            if (frame.Masked && maskingKey != null)
            {
                for (int i = 0; i < frame.Payload.Length; i++)
                {
                    frame.Payload[i] ^= maskingKey[i % 4];
                }
            }
            
            return frame;
        }

        public byte[] Encode(bool maskData = false)
        {
            using var ms = new MemoryStream();
            
            // Byte 1: FIN, RSV, OpCode
            byte byte1 = (byte)(Fin ? 0x80 : 0x00);
            byte1 |= (byte)OpCode;
            ms.WriteByte(byte1);
            
            // Byte 2: Mask, Payload length
            byte byte2 = (byte)(maskData ? 0x80 : 0x00);
            long payloadLength = Payload?.Length ?? 0;
            
            if (payloadLength < 126)
            {
                byte2 |= (byte)payloadLength;
                ms.WriteByte(byte2);
            }
            else if (payloadLength < 65536)
            {
                byte2 |= 126;
                ms.WriteByte(byte2);
                byte[] lengthBytes = BitConverter.GetBytes((ushort)payloadLength);
                if (BitConverter.IsLittleEndian)
                    Array.Reverse(lengthBytes);
                ms.Write(lengthBytes, 0, 2);
            }
            else
            {
                byte2 |= 127;
                ms.WriteByte(byte2);
                byte[] lengthBytes = BitConverter.GetBytes((ulong)payloadLength);
                if (BitConverter.IsLittleEndian)
                    Array.Reverse(lengthBytes);
                ms.Write(lengthBytes, 0, 8);
            }
            
            // Masking key (if needed)
            byte[] maskingKey = null;
            if (maskData && payloadLength > 0)
            {
                maskingKey = new byte[4];
                new Random().NextBytes(maskingKey);
                ms.Write(maskingKey, 0, 4);
            }
            
            // Payload
            if (Payload != null && Payload.Length > 0)
            {
                byte[] payload = (byte[])Payload.Clone();
                
                if (maskData && maskingKey != null)
                {
                    for (int i = 0; i < payload.Length; i++)
                    {
                        payload[i] ^= maskingKey[i % 4];
                    }
                }
                
                ms.Write(payload, 0, payload.Length);
            }
            
            return ms.ToArray();
        }

        public static WebSocketFrame CreateTextFrame(string text)
        {
            return new WebSocketFrame
            {
                Fin = true,
                OpCode = OpCode.Text,
                Payload = Encoding.UTF8.GetBytes(text)
            };
        }

        public static WebSocketFrame CreateCloseFrame()
        {
            return new WebSocketFrame
            {
                Fin = true,
                OpCode = OpCode.Close,
                Payload = new byte[0]
            };
        }

        public static WebSocketFrame CreatePingFrame()
        {
            return new WebSocketFrame
            {
                Fin = true,
                OpCode = OpCode.Ping,
                Payload = new byte[0]
            };
        }

        public static WebSocketFrame CreatePongFrame()
        {
            return new WebSocketFrame
            {
                Fin = true,
                OpCode = OpCode.Pong,
                Payload = new byte[0]
            };
        }

        public string GetTextPayload()
        {
            if (Payload == null) return string.Empty;
            return Encoding.UTF8.GetString(Payload);
        }
    }

    // ===== WEBSOCKET CONNECTION =====
    public class WebSocketConnection
    {
        private readonly TcpClient _client;
        private readonly NetworkStream _stream;
        private readonly string _id;
        private readonly bool _isServer;
        private bool _isOpen = true;

        public string Id => _id;
        public bool IsOpen => _isOpen;

        public event Action<string> OnMessage;
        public event Action OnClose;

        public WebSocketConnection(TcpClient client, NetworkStream stream, bool isServer)
        {
            _client = client;
            _stream = stream;
            _isServer = isServer;
            _id = Guid.NewGuid().ToString().Substring(0, 8);
        }

        public async Task StartReceiving(CancellationToken token)
        {
            try
            {
                while (_isOpen && !token.IsCancellationRequested)
                {
                    var frame = await Task.Run(() => WebSocketFrame.ParseFrame(_stream), token);
                    
                    if (frame == null)
                    {
                        Close();
                        break;
                    }
                    
                    switch (frame.OpCode)
                    {
                        case OpCode.Text:
                            string message = frame.GetTextPayload();
                            OnMessage?.Invoke(message);
                            break;
                        
                        case OpCode.Binary:
                            // Handle binary data
                            break;
                        
                        case OpCode.Close:
                            Close();
                            break;
                        
                        case OpCode.Ping:
                            SendFrame(WebSocketFrame.CreatePongFrame());
                            break;
                        
                        case OpCode.Pong:
                            // Handle pong
                            break;
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Connection {_id} error: {ex.Message}");
                Close();
            }
        }

        public void SendText(string text)
        {
            var frame = WebSocketFrame.CreateTextFrame(text);
            SendFrame(frame);
        }

        private void SendFrame(WebSocketFrame frame)
        {
            if (!_isOpen) return;
            
            try
            {
                byte[] data = frame.Encode(maskData: !_isServer);
                _stream.Write(data, 0, data.Length);
                _stream.Flush();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Send error: {ex.Message}");
                Close();
            }
        }

        public void Close()
        {
            if (!_isOpen) return;
            
            _isOpen = false;
            
            try
            {
                SendFrame(WebSocketFrame.CreateCloseFrame());
            }
            catch { }
            
            OnClose?.Invoke();
            
            _stream?.Close();
            _client?.Close();
        }
    }

    // ===== WEBSOCKET SERVER =====
    public class WebSocketServer
    {
        private readonly int _port;
        private TcpListener _listener;
        private readonly ConcurrentDictionary<string, WebSocketConnection> _connections = new();
        private CancellationTokenSource _cts;

        public event Action<WebSocketConnection> OnClientConnected;
        public event Action<WebSocketConnection> OnClientDisconnected;

        public WebSocketServer(int port = 8080)
        {
            _port = port;
        }

        public void Start()
        {
            _cts = new CancellationTokenSource();
            _listener = new TcpListener(IPAddress.Any, _port);
            _listener.Start();
            
            Console.WriteLine($"WebSocket server started on port {_port}");
            
            Task.Run(() => AcceptClients(_cts.Token));
        }

        public void Stop()
        {
            _cts?.Cancel();
            _listener?.Stop();
            
            foreach (var conn in _connections.Values)
            {
                conn.Close();
            }
            
            _connections.Clear();
            Console.WriteLine("WebSocket server stopped");
        }

        private async Task AcceptClients(CancellationToken token)
        {
            while (!token.IsCancellationRequested)
            {
                try
                {
                    var client = await _listener.AcceptTcpClientAsync();
                    _ = Task.Run(() => HandleClient(client, token), token);
                }
                catch (Exception ex) when (token.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Accept error: {ex.Message}");
                }
            }
        }

        private async Task HandleClient(TcpClient client, CancellationToken token)
        {
            NetworkStream stream = client.GetStream();
            
            try
            {
                // Perform WebSocket handshake
                if (!await PerformHandshake(stream))
                {
                    client.Close();
                    return;
                }
                
                var connection = new WebSocketConnection(client, stream, isServer: true);
                _connections[connection.Id] = connection;
                
                connection.OnClose += () =>
                {
                    _connections.TryRemove(connection.Id, out _);
                    OnClientDisconnected?.Invoke(connection);
                    Console.WriteLine($"Client {connection.Id} disconnected");
                };
                
                OnClientConnected?.Invoke(connection);
                Console.WriteLine($"Client {connection.Id} connected");
                
                await connection.StartReceiving(token);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Client handler error: {ex.Message}");
                client.Close();
            }
        }

        private async Task<bool> PerformHandshake(NetworkStream stream)
        {
            byte[] buffer = new byte[4096];
            int bytesRead = await stream.ReadAsync(buffer, 0, buffer.Length);
            string request = Encoding.UTF8.GetString(buffer, 0, bytesRead);
            
            // Parse WebSocket key
            string key = null;
            foreach (var line in request.Split('\n'))
            {
                if (line.StartsWith("Sec-WebSocket-Key:"))
                {
                    key = line.Substring(18).Trim();
                    break;
                }
            }
            
            if (string.IsNullOrEmpty(key))
                return false;
            
            // Generate accept key
            string acceptKey = ComputeWebSocketAcceptKey(key);
            
            // Send handshake response
            string response = "HTTP/1.1 101 Switching Protocols\r\n" +
                            "Upgrade: websocket\r\n" +
                            "Connection: Upgrade\r\n" +
                            $"Sec-WebSocket-Accept: {acceptKey}\r\n" +
                            "\r\n";
            
            byte[] responseBytes = Encoding.UTF8.GetBytes(response);
            await stream.WriteAsync(responseBytes, 0, responseBytes.Length);
            
            return true;
        }

        private string ComputeWebSocketAcceptKey(string key)
        {
            const string guid = "258EAFA5-E914-47DA-95CA-C5AB0DC85B11";
            string combined = key + guid;
            byte[] hash = SHA1.Create().ComputeHash(Encoding.UTF8.GetBytes(combined));
            return Convert.ToBase64String(hash);
        }

        public void Broadcast(string message)
        {
            foreach (var connection in _connections.Values)
            {
                connection.SendText(message);
            }
        }

        public int ConnectionCount => _connections.Count;
    }

    // ===== WEBSOCKET CLIENT =====
    public class WebSocketClient
    {
        private TcpClient _client;
        private WebSocketConnection _connection;
        private CancellationTokenSource _cts;

        public event Action<string> OnMessage;
        public event Action OnConnected;
        public event Action OnDisconnected;

        public bool IsConnected => _connection?.IsOpen ?? false;

        public async Task<bool> Connect(string host, int port)
        {
            try
            {
                _client = new TcpClient();
                await _client.ConnectAsync(host, port);
                
                NetworkStream stream = _client.GetStream();
                
                // Perform handshake
                if (!await PerformHandshake(stream, host, port))
                {
                    _client.Close();
                    return false;
                }
                
                _connection = new WebSocketConnection(_client, stream, isServer: false);
                _connection.OnMessage += (msg) => OnMessage?.Invoke(msg);
                _connection.OnClose += () => OnDisconnected?.Invoke();
                
                _cts = new CancellationTokenSource();
                _ = Task.Run(() => _connection.StartReceiving(_cts.Token));
                
                OnConnected?.Invoke();
                return true;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Connection error: {ex.Message}");
                return false;
            }
        }

        private async Task<bool> PerformHandshake(NetworkStream stream, string host, int port)
        {
            // Generate random key
            byte[] keyBytes = new byte[16];
            new Random().NextBytes(keyBytes);
            string key = Convert.ToBase64String(keyBytes);
            
            // Send handshake request
            string request = $"GET / HTTP/1.1\r\n" +
                           $"Host: {host}:{port}\r\n" +
                           "Upgrade: websocket\r\n" +
                           "Connection: Upgrade\r\n" +
                           $"Sec-WebSocket-Key: {key}\r\n" +
                           "Sec-WebSocket-Version: 13\r\n" +
                           "\r\n";
            
            byte[] requestBytes = Encoding.UTF8.GetBytes(request);
            await stream.WriteAsync(requestBytes, 0, requestBytes.Length);
            
            // Read response
            byte[] buffer = new byte[4096];
            int bytesRead = await stream.ReadAsync(buffer, 0, buffer.Length);
            string response = Encoding.UTF8.GetString(buffer, 0, bytesRead);
            
            return response.Contains("101 Switching Protocols");
        }

        public void Send(string message)
        {
            _connection?.SendText(message);
        }

        public void Disconnect()
        {
            _cts?.Cancel();
            _connection?.Close();
            _client?.Close();
        }
    }

    // ===== CHAT APPLICATION DEMO =====
    class ChatServer
    {
        private readonly WebSocketServer _server;
        private readonly ConcurrentDictionary<string, string> _userNames = new();

        public ChatServer(int port = 8080)
        {
            _server = new WebSocketServer(port);
            
            _server.OnClientConnected += (conn) =>
            {
                _userNames[conn.Id] = $"User{conn.Id}";
                
                conn.OnMessage += (message) => HandleMessage(conn, message);
                
                _server.Broadcast($"[System] {_userNames[conn.Id]} joined the chat");
            };
            
            _server.OnClientDisconnected += (conn) =>
            {
                if (_userNames.TryRemove(conn.Id, out string userName))
                {
                    _server.Broadcast($"[System] {userName} left the chat");
                }
            };
        }

        private void HandleMessage(WebSocketConnection conn, string message)
        {
            string userName = _userNames.GetValueOrDefault(conn.Id, "Unknown");
            
            if (message.StartsWith("/name "))
            {
                string newName = message.Substring(6).Trim();
                string oldName = userName;
                _userNames[conn.Id] = newName;
                _server.Broadcast($"[System] {oldName} is now known as {newName}");
            }
            else
            {
                Console.WriteLine($"[{userName}] {message}");
                _server.Broadcast($"[{userName}] {message}");
            }
        }

        public void Start() => _server.Start();
        public void Stop() => _server.Stop();
    }

    // ===== MAIN PROGRAM =====
    class Program
    {
        static async Task Main(string[] args)
        {
            Console.WriteLine("=== WebSocket Protocol Implementation ===\n");
            Console.WriteLine("Starting chat server...\n");
            
            var chatServer = new ChatServer(port: 8080);
            chatServer.Start();
            
            await Task.Delay(1000);
            
            // Simulate multiple clients
            var clients = new List<WebSocketClient>();
            
            for (int i = 1; i <= 3; i++)
            {
                var client = new WebSocketClient();
                
                int clientId = i;
                client.OnConnected += () => Console.WriteLine($"Client {clientId} connected");
                client.OnMessage += (msg) => Console.WriteLine($"Client {clientId} received: {msg}");
                
                if (await client.Connect("127.0.0.1", 8080))
                {
                    clients.Add(client);
                    await Task.Delay(500);
                    
                    // Set name
                    client.Send($"/name Alice{i}");
                    await Task.Delay(500);
                }
            }
            
            // Simulate chat messages
            await Task.Delay(1000);
            
            if (clients.Count >= 3)
            {
                clients[0].Send("Hello everyone!");
                await Task.Delay(500);
                
                clients[1].Send("Hi there!");
                await Task.Delay(500);
                
                clients[2].Send("Good to see you all!");
                await Task.Delay(500);
                
                clients[0].Send("How is everyone doing?");
                await Task.Delay(1000);
            }
            
            Console.WriteLine("\nPress Enter to disconnect clients and stop server...");
            Console.ReadLine();
            
            // Cleanup
            foreach (var client in clients)
            {
                client.Disconnect();
            }
            
            await Task.Delay(500);
            chatServer.Stop();
            
            Console.WriteLine("\nDemo complete!");
        }
    }
}
