/*
 * CLI Calculator - Perform basic arithmetic operations
 * Compile: csc cli-calculator.cs
 * Run: ./cli-calculator.exe or mono cli-calculator.exe
 */

using System;

class CliCalculator
{
    static void Main()
    {
        Console.WriteLine("=== CLI Calculator ===");
        Console.WriteLine("Operations: +, -, *, /");
        
        try
        {
            Console.Write("Enter first number: ");
            double num1 = Convert.ToDouble(Console.ReadLine());
            
            Console.Write("Enter operator (+, -, *, /): ");
            string op = Console.ReadLine();
            
            Console.Write("Enter second number: ");
            double num2 = Convert.ToDouble(Console.ReadLine());
            
            double result;
            
            switch (op)
            {
                case "+":
                    result = num1 + num2;
                    break;
                case "-":
                    result = num1 - num2;
                    break;
                case "*":
                    result = num1 * num2;
                    break;
                case "/":
                    if (num2 == 0)
                    {
                        Console.WriteLine("Error: Cannot divide by zero");
                        return;
                    }
                    result = num1 / num2;
                    break;
                default:
                    Console.WriteLine("Error: Invalid operator");
                    return;
            }
            
            Console.WriteLine($"Result: {num1} {op} {num2} = {result}");
        }
        catch (FormatException)
        {
            Console.WriteLine("Error: Invalid number input");
        }
    }
}
