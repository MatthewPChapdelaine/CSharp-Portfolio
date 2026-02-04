using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Collections.Concurrent;

namespace MultiThreadedServer
{
    /// <summary>
    /// A concurrent TCP server that handles multiple clients using a thread pool.
    /// Implements connection pooling and graceful shutdown.
    /// </summary>
    public class ThreadPoolServer
    {
        private TcpListener listener;
        private ConcurrentBag<TcpClient> clients;
        private CancellationTokenSource cts;
        private readonly int maxThreads;
        private readonly int port;
        private SemaphoreSlim connectionSemaphore;

        public ThreadPoolServer(int port, int maxThreads = 10)
        {
            this.port = port;
            this.maxThreads = maxThreads;
            this.clients = new ConcurrentBag<TcpClient>();
            this.cts = new CancellationTokenSource();
            this.connectionSemaphore = new SemaphoreSlim(maxThreads, maxThreads);
        }

        public void Start()
        {
            try
            {
                listener = new TcpListener(IPAddress.Any, port);
                listener.Start();
                Console.WriteLine($"Server started on port {port} with max {maxThreads} threads");

                // Accept connections in a separate thread
                Thread acceptThread = new Thread(AcceptClients);
                acceptThread.Start();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error starting server: {ex.Message}");
            }
        }

        private void AcceptClients()
        {
            while (!cts.Token.IsCancellationRequested)
            {
                try
                {
                    if (listener.Pending())
                    {
                        TcpClient client = listener.AcceptTcpClient();
                        clients.Add(client);
                        
                        // Use thread pool to handle client
                        ThreadPool.QueueUserWorkItem(HandleClient, client);
                        Console.WriteLine($"Client connected. Total clients: {clients.Count}");
                    }
                    Thread.Sleep(100);
                }
                catch (Exception ex)
                {
                    if (!cts.Token.IsCancellationRequested)
                    {
                        Console.WriteLine($"Error accepting client: {ex.Message}");
                    }
                }
            }
        }

        private void HandleClient(object obj)
        {
            TcpClient client = (TcpClient)obj;
            connectionSemaphore.Wait();

            try
            {
                NetworkStream stream = client.GetStream();
                byte[] buffer = new byte[1024];
                int bytesRead;

                // Send welcome message
                string welcome = "Welcome to Multi-Threaded Server!\n";
                byte[] welcomeBytes = Encoding.UTF8.GetBytes(welcome);
                stream.Write(welcomeBytes, 0, welcomeBytes.Length);

                while ((bytesRead = stream.Read(buffer, 0, buffer.Length)) != 0)
                {
                    string message = Encoding.UTF8.GetString(buffer, 0, bytesRead).Trim();
                    Console.WriteLine($"Received: {message}");

                    if (message.ToLower() == "quit")
                    {
                        break;
                    }

                    // Echo back with timestamp
                    string response = $"[{DateTime.Now:HH:mm:ss}] Echo: {message}\n";
                    byte[] responseBytes = Encoding.UTF8.GetBytes(response);
                    stream.Write(responseBytes, 0, responseBytes.Length);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error handling client: {ex.Message}");
            }
            finally
            {
                client.Close();
                connectionSemaphore.Release();
                Console.WriteLine($"Client disconnected. Active connections: {maxThreads - connectionSemaphore.CurrentCount}");
            }
        }

        public void Stop()
        {
            Console.WriteLine("Stopping server...");
            cts.Cancel();
            listener?.Stop();
            
            foreach (var client in clients)
            {
                client?.Close();
            }
            
            Console.WriteLine("Server stopped.");
        }
    }

    class Program
    {
        static void Main(string[] args)
        {
            Console.WriteLine("=== Multi-Threaded TCP Server ===\n");
            
            int port = 8080;
            if (args.Length > 0)
            {
                int.TryParse(args[0], out port);
            }

            ThreadPoolServer server = new ThreadPoolServer(port, maxThreads: 5);
            server.Start();

            Console.WriteLine("\nPress 'Q' to stop the server...");
            while (Console.ReadKey(true).Key != ConsoleKey.Q) { }

            server.Stop();
        }
    }
}

/*
COMPILE & RUN INSTRUCTIONS:
-----------------------------
# Compile:
csc Server.cs

# Run:
./Server.exe
# Or with custom port:
./Server.exe 9000

# Test with telnet or nc:
telnet localhost 8080
# Or:
echo "Hello Server" | nc localhost 8080

FEATURES:
---------
- Thread pool for efficient resource management
- Semaphore-based connection limiting
- Concurrent client handling
- Graceful shutdown
- Echo server with timestamps
- Error handling and logging
*/
