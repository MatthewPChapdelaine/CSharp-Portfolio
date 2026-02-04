using Serilog;

Log.Logger = new LoggerConfiguration()
    .WriteTo.Console()
    .CreateLogger();

Log.Information("C# Lightsaber initialized!");
Console.WriteLine("Hello, World!");

Log.CloseAndFlush();
