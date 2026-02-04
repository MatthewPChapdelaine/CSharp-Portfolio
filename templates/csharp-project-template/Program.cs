using System;

class Program
{
    static string Greet(string name)
    {
        return $"Hello, {name}!";
    }
    
    static void Main()
    {
        Console.WriteLine("C# Project Template");
        Console.WriteLine(Greet("World"));
    }
}
