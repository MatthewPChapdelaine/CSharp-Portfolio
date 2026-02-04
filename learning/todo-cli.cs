/*
 * TODO CLI - Simple task manager
 * Compile: csc todo-cli.cs
 * Run: ./todo-cli.exe or mono todo-cli.exe
 */

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

class Todo
{
    public string Task { get; set; }
    public bool Done { get; set; }
}

class TodoCli
{
    const string TODO_FILE = "todos.txt";
    static List<Todo> todos = new List<Todo>();
    
    static void LoadTodos()
    {
        if (!File.Exists(TODO_FILE)) return;
        
        foreach (string line in File.ReadAllLines(TODO_FILE))
        {
            string[] parts = line.Split('|');
            if (parts.Length == 2)
            {
                todos.Add(new Todo
                {
                    Task = parts[1],
                    Done = parts[0] == "1"
                });
            }
        }
    }
    
    static void SaveTodos()
    {
        var lines = todos.Select(t => $"{(t.Done ? "1" : "0")}|{t.Task}");
        File.WriteAllLines(TODO_FILE, lines);
    }
    
    static void ListTodos()
    {
        if (todos.Count == 0)
        {
            Console.WriteLine("No tasks yet!");
            return;
        }
        
        Console.WriteLine("\n=== Your Tasks ===");
        for (int i = 0; i < todos.Count; i++)
        {
            char status = todos[i].Done ? 'X' : ' ';
            Console.WriteLine($"{i + 1}. [{status}] {todos[i].Task}");
        }
    }
    
    static void AddTodo(string task)
    {
        todos.Add(new Todo { Task = task, Done = false });
        SaveTodos();
        Console.WriteLine($"Added: {task}");
    }
    
    static void CompleteTodo(int index)
    {
        if (index > 0 && index <= todos.Count)
        {
            todos[index - 1].Done = true;
            SaveTodos();
            Console.WriteLine($"Completed: {todos[index - 1].Task}");
        }
        else
        {
            Console.WriteLine("Invalid task number");
        }
    }
    
    static void Main()
    {
        LoadTodos();
        
        while (true)
        {
            Console.WriteLine("\n=== TODO CLI ===");
            Console.WriteLine("1. List tasks");
            Console.WriteLine("2. Add task");
            Console.WriteLine("3. Complete task");
            Console.WriteLine("4. Exit");
            Console.Write("\nChoice: ");
            
            string choice = Console.ReadLine();
            
            switch (choice)
            {
                case "1":
                    ListTodos();
                    break;
                case "2":
                    Console.Write("Enter task: ");
                    AddTodo(Console.ReadLine());
                    break;
                case "3":
                    ListTodos();
                    Console.Write("Task number to complete: ");
                    if (int.TryParse(Console.ReadLine(), out int num))
                    {
                        CompleteTodo(num);
                    }
                    else
                    {
                        Console.WriteLine("Invalid number");
                    }
                    break;
                case "4":
                    Console.WriteLine("Goodbye!");
                    return;
                default:
                    Console.WriteLine("Invalid choice");
                    break;
            }
        }
    }
}
