using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace MiniWebFramework
{
    public class HttpRequest
    {
        public string Method { get; set; }
        public string Path { get; set; }
        public Dictionary<string, string> Headers { get; set; } = new Dictionary<string, string>();
        public Dictionary<string, string> Query { get; set; } = new Dictionary<string, string>();
        public string Body { get; set; }
    }

    public class HttpResponse
    {
        public int StatusCode { get; set; } = 200;
        public Dictionary<string, string> Headers { get; set; } = new Dictionary<string, string>();
        public string Body { get; set; }

        public HttpResponse()
        {
            Headers["Content-Type"] = "text/html; charset=utf-8";
        }

        public void Json(object obj)
        {
            Headers["Content-Type"] = "application/json";
            Body = System.Text.Json.JsonSerializer.Serialize(obj);
        }

        public void Text(string text)
        {
            Headers["Content-Type"] = "text/plain";
            Body = text;
        }

        public void Html(string html)
        {
            Headers["Content-Type"] = "text/html";
            Body = html;
        }
    }

    public delegate Task<bool> Middleware(HttpRequest request, HttpResponse response);
    public delegate Task RouteHandler(HttpRequest request, HttpResponse response);

    public class Route
    {
        public string Method { get; set; }
        public Regex Pattern { get; set; }
        public RouteHandler Handler { get; set; }
        public Dictionary<string, int> Params { get; set; } = new Dictionary<string, int>();

        public Route(string method, string pattern, RouteHandler handler)
        {
            Method = method.ToUpper();
            Handler = handler;

            string regexPattern = "^" + Regex.Replace(pattern, @":(\w+)", match =>
            {
                Params[match.Groups[1].Value] = Params.Count;
                return @"([^/]+)";
            }) + "$";

            Pattern = new Regex(regexPattern);
        }

        public bool Matches(string method, string path, out Dictionary<string, string> parameters)
        {
            parameters = new Dictionary<string, string>();
            
            if (Method != method.ToUpper())
                return false;

            var match = Pattern.Match(path);
            if (!match.Success)
                return false;

            foreach (var param in Params)
            {
                parameters[param.Key] = match.Groups[param.Value + 1].Value;
            }

            return true;
        }
    }

    public class WebFramework
    {
        private HttpListener listener;
        private List<Route> routes = new List<Route>();
        private List<Middleware> middlewares = new List<Middleware>();
        private bool isRunning;

        public void Use(Middleware middleware) => middlewares.Add(middleware);
        public void Get(string pattern, RouteHandler handler) => routes.Add(new Route("GET", pattern, handler));
        public void Post(string pattern, RouteHandler handler) => routes.Add(new Route("POST", pattern, handler));

        public async Task Listen(int port)
        {
            listener = new HttpListener();
            listener.Prefixes.Add($"http://localhost:{port}/");
            listener.Start();
            isRunning = true;

            Console.WriteLine($"Server listening on http://localhost:{port}");

            while (isRunning)
            {
                try
                {
                    HttpListenerContext context = await listener.GetContextAsync();
                    _ = Task.Run(() => HandleRequest(context));
                }
                catch (Exception ex)
                {
                    if (isRunning)
                        Console.WriteLine($"Error: {ex.Message}");
                }
            }
        }

        private async Task HandleRequest(HttpListenerContext context)
        {
            try
            {
                HttpRequest request = ParseRequest(context.Request);
                HttpResponse response = new HttpResponse();

                foreach (var middleware in middlewares)
                {
                    if (!await middleware(request, response))
                    {
                        await SendResponse(context.Response, response);
                        return;
                    }
                }

                bool routeFound = false;
                foreach (var route in routes)
                {
                    if (route.Matches(request.Method, request.Path, out var parameters))
                    {
                        request.Query = parameters;
                        await route.Handler(request, response);
                        routeFound = true;
                        break;
                    }
                }

                if (!routeFound)
                {
                    response.StatusCode = 404;
                    response.Html("<h1>404 Not Found</h1>");
                }

                await SendResponse(context.Response, response);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error handling request: {ex.Message}");
            }
        }

        private HttpRequest ParseRequest(HttpListenerRequest req)
        {
            HttpRequest request = new HttpRequest
            {
                Method = req.HttpMethod,
                Path = req.Url.AbsolutePath
            };

            foreach (string key in req.Headers.AllKeys)
            {
                request.Headers[key] = req.Headers[key];
            }

            foreach (string key in req.QueryString.AllKeys)
            {
                if (key != null)
                    request.Query[key] = req.QueryString[key];
            }

            if (req.HasEntityBody)
            {
                using (StreamReader reader = new StreamReader(req.InputStream))
                {
                    request.Body = reader.ReadToEnd();
                }
            }

            return request;
        }

        private async Task SendResponse(HttpListenerResponse res, HttpResponse response)
        {
            res.StatusCode = response.StatusCode;
            
            foreach (var header in response.Headers)
            {
                res.Headers[header.Key] = header.Value;
            }

            byte[] buffer = Encoding.UTF8.GetBytes(response.Body ?? "");
            res.ContentLength64 = buffer.Length;
            await res.OutputStream.WriteAsync(buffer, 0, buffer.Length);
            res.Close();
        }
    }

    class Program
    {
        static async Task Main(string[] args)
        {
            var app = new WebFramework();

            app.Use(async (req, res) =>
            {
                Console.WriteLine($"{req.Method} {req.Path}");
                return true;
            });

            app.Get("/", async (req, res) =>
            {
                res.Html("<h1>Welcome to Mini Web Framework!</h1><p>Try /api/hello or /user/:id</p>");
            });

            app.Get("/api/hello", async (req, res) =>
            {
                res.Json(new { message = "Hello, World!", timestamp = DateTime.Now });
            });

            app.Get("/user/:id", async (req, res) =>
            {
                string userId = req.Query["id"];
                res.Html($"<h1>User Profile</h1><p>User ID: {userId}</p>");
            });

            Console.WriteLine("=== Mini Web Framework ===\n");
            await app.Listen(8080);
        }
    }
}

/*
COMPILE & RUN:
--------------
csc WebFramework.cs
./WebFramework.exe

TEST:
-----
curl http://localhost:8080/
curl http://localhost:8080/api/hello
curl http://localhost:8080/user/123
*/
