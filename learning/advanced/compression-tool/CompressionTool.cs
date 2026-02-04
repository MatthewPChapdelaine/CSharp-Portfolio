using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

public class HuffmanNode : IComparable<HuffmanNode>
{
    public char Character;
    public int Frequency;
    public HuffmanNode Left, Right;
    public bool IsLeaf => Left == null && Right == null;
    public int CompareTo(HuffmanNode other) => Frequency.CompareTo(other.Frequency);
}

public class HuffmanEncoder
{
    private HuffmanNode root;
    private Dictionary<char, string> codeTable = new Dictionary<char, string>();

    public (string bits, Dictionary<char, string> codes) Encode(string text)
    {
        var frequencies = text.GroupBy(c => c).ToDictionary(g => g.Key, g => g.Count());
        root = BuildTree(frequencies);
        GenerateCodeTable(root, "");
        return (string.Concat(text.Select(c => codeTable[c])), codeTable);
    }

    private HuffmanNode BuildTree(Dictionary<char, int> frequencies)
    {
        var pq = new SortedSet<HuffmanNode>(frequencies.Select(kvp => 
            new HuffmanNode { Character = kvp.Key, Frequency = kvp.Value }));

        while (pq.Count > 1)
        {
            var left = pq.Min; pq.Remove(left);
            var right = pq.Min; pq.Remove(right);
            pq.Add(new HuffmanNode { Frequency = left.Frequency + right.Frequency, Left = left, Right = right });
        }
        return pq.Min;
    }

    private void GenerateCodeTable(HuffmanNode node, string code)
    {
        if (node == null) return;
        if (node.IsLeaf) { codeTable[node.Character] = code.Length > 0 ? code : "0"; return; }
        GenerateCodeTable(node.Left, code + "0");
        GenerateCodeTable(node.Right, code + "1");
    }

    public string Decode(string bits)
    {
        var sb = new StringBuilder();
        var current = root;
        foreach (char bit in bits)
        {
            current = bit == '0' ? current.Left : current.Right;
            if (current.IsLeaf) { sb.Append(current.Character); current = root; }
        }
        return sb.ToString();
    }
}

class Program
{
    static void Main(string[] args)
    {
        Console.WriteLine("=== Huffman Compression Tool ===\n");
        
        string text = "HUFFMAN COMPRESSION IS AWESOME!";
        Console.WriteLine($"Original: {text}");
        
        var encoder = new HuffmanEncoder();
        var (encoded, codes) = encoder.Encode(text);
        
        Console.WriteLine($"\nEncoded: {encoded.Substring(0, Math.Min(50, encoded.Length))}...");
        Console.WriteLine($"Original bits: {text.Length * 8}");
        Console.WriteLine($"Compressed bits: {encoded.Length}");
        Console.WriteLine($"Compression: {(1 - (double)encoded.Length / (text.Length * 8)) * 100:F1}%");
        
        string decoded = encoder.Decode(encoded);
        Console.WriteLine($"\nDecoded: {decoded}");
        Console.WriteLine($"Match: {decoded == text}");
    }
}

/*
COMPILE & RUN:
--------------
csc CompressionTool.cs
./CompressionTool.exe
*/
