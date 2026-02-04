/*
 * File Reader - Read and display file contents
 * Compile: csc file-reader.cs
 * Run: ./file-reader.exe <filename> or mono file-reader.exe <filename>
 */

using System;
using System.IO;

class FileReader
{
    static void Main(string[] args)
    {
        if (args.Length != 1)
        {
            Console.WriteLine($"Usage: {AppDomain.CurrentDomain.FriendlyName} <filename>");
            return;
        }
        
        string filename = args[0];
        
        try
        {
            if (!File.Exists(filename))
            {
                Console.WriteLine($"Error: File '{filename}' not found");
                return;
            }
            
            string contents = File.ReadAllText(filename);
            Console.WriteLine($"=== Contents of {filename} ===");
            Console.Write(contents);
            Console.WriteLine($"\n=== End of file ({contents.Length} characters) ===");
        }
        catch (Exception e)
        {
            Console.WriteLine($"Error reading file: {e.Message}");
        }
    }
}
