using System;
using System.Collections.Generic;
using System.Diagnostics;

public class ObjectPool<T> where T : new()
{
    private readonly Stack<T> pool = new Stack<T>();
    private readonly int maxSize;
    private int created = 0;

    public ObjectPool(int maxSize = 100) => this.maxSize = maxSize;

    public T Acquire()
    {
        if (pool.Count > 0) return pool.Pop();
        created++;
        return new T();
    }

    public void Release(T obj)
    {
        if (pool.Count < maxSize) pool.Push(obj);
    }

    public int AvailableCount => pool.Count;
    public int TotalCreated => created;
}

public class MemoryBlock
{
    public byte[] Data;
    public int Size;

    public void Initialize(int size)
    {
        Size = size;
        if (Data == null || Data.Length < size)
            Data = new byte[size];
    }
}

class Program
{
    static void Main()
    {
        Console.WriteLine("=== Memory Pool Benchmark ===\n");

        const int ITERATIONS = 100000;
        const int BLOCK_SIZE = 1024;

        // Without pool
        var sw = Stopwatch.StartNew();
        for (int i = 0; i < ITERATIONS; i++)
        {
            var block = new MemoryBlock();
            block.Initialize(BLOCK_SIZE);
        }
        sw.Stop();
        Console.WriteLine($"Without Pool: {sw.ElapsedMilliseconds}ms");

        // With pool
        var pool = new ObjectPool<MemoryBlock>(100);
        sw = Stopwatch.StartNew();
        for (int i = 0; i < ITERATIONS; i++)
        {
            var block = pool.Acquire();
            block.Initialize(BLOCK_SIZE);
            pool.Release(block);
        }
        sw.Stop();
        Console.WriteLine($"With Pool:    {sw.ElapsedMilliseconds}ms");
        Console.WriteLine($"\nObjects created: {pool.TotalCreated}");
        Console.WriteLine($"Objects pooled: {pool.AvailableCount}");
        Console.WriteLine($"Speedup: {(ITERATIONS / (double)pool.TotalCreated):F1}x reuse");
    }
}

/*
COMPILE & RUN:
--------------
csc MemoryPool.cs
./MemoryPool.exe
*/
