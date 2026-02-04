// Compile: csc /out:DataStructures.exe DataStructures.cs
// Run: ./DataStructures.exe
// Or with dotnet: dotnet run DataStructures.cs

using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

namespace IntermediateCSharp
{
    // Linked List Implementation
    public class LinkedListNode<T>
    {
        public T Value { get; set; }
        public LinkedListNode<T> Next { get; set; }

        public LinkedListNode(T value)
        {
            Value = value;
            Next = null;
        }
    }

    public class CustomLinkedList<T>
    {
        private LinkedListNode<T> _head;
        private int _count;

        public int Count => _count;

        public void AddFirst(T value)
        {
            var newNode = new LinkedListNode<T>(value) { Next = _head };
            _head = newNode;
            _count++;
        }

        public void AddLast(T value)
        {
            var newNode = new LinkedListNode<T>(value);
            
            if (_head == null)
            {
                _head = newNode;
            }
            else
            {
                var current = _head;
                while (current.Next != null)
                    current = current.Next;
                current.Next = newNode;
            }
            _count++;
        }

        public bool Remove(T value)
        {
            if (_head == null) return false;

            if (EqualityComparer<T>.Default.Equals(_head.Value, value))
            {
                _head = _head.Next;
                _count--;
                return true;
            }

            var current = _head;
            while (current.Next != null)
            {
                if (EqualityComparer<T>.Default.Equals(current.Next.Value, value))
                {
                    current.Next = current.Next.Next;
                    _count--;
                    return true;
                }
                current = current.Next;
            }
            return false;
        }

        public bool Contains(T value)
        {
            var current = _head;
            while (current != null)
            {
                if (EqualityComparer<T>.Default.Equals(current.Value, value))
                    return true;
                current = current.Next;
            }
            return false;
        }

        public void Reverse()
        {
            LinkedListNode<T> prev = null;
            var current = _head;

            while (current != null)
            {
                var next = current.Next;
                current.Next = prev;
                prev = current;
                current = next;
            }
            _head = prev;
        }

        public List<T> ToList()
        {
            var list = new List<T>();
            var current = _head;
            while (current != null)
            {
                list.Add(current.Value);
                current = current.Next;
            }
            return list;
        }
    }

    // Binary Search Tree Implementation
    public class BSTNode<T> where T : IComparable<T>
    {
        public T Value { get; set; }
        public BSTNode<T> Left { get; set; }
        public BSTNode<T> Right { get; set; }

        public BSTNode(T value)
        {
            Value = value;
        }
    }

    public class BinarySearchTree<T> where T : IComparable<T>
    {
        private BSTNode<T> _root;
        private int _count;

        public int Count => _count;

        public void Insert(T value)
        {
            _root = InsertRecursive(_root, value);
            _count++;
        }

        private BSTNode<T> InsertRecursive(BSTNode<T> node, T value)
        {
            if (node == null)
                return new BSTNode<T>(value);

            int comparison = value.CompareTo(node.Value);
            if (comparison < 0)
                node.Left = InsertRecursive(node.Left, value);
            else if (comparison > 0)
                node.Right = InsertRecursive(node.Right, value);

            return node;
        }

        public bool Search(T value)
        {
            return SearchRecursive(_root, value);
        }

        private bool SearchRecursive(BSTNode<T> node, T value)
        {
            if (node == null) return false;

            int comparison = value.CompareTo(node.Value);
            if (comparison == 0) return true;
            if (comparison < 0) return SearchRecursive(node.Left, value);
            return SearchRecursive(node.Right, value);
        }

        public bool Delete(T value)
        {
            int initialCount = _count;
            _root = DeleteRecursive(_root, value);
            return _count < initialCount;
        }

        private BSTNode<T> DeleteRecursive(BSTNode<T> node, T value)
        {
            if (node == null) return null;

            int comparison = value.CompareTo(node.Value);
            
            if (comparison < 0)
            {
                node.Left = DeleteRecursive(node.Left, value);
            }
            else if (comparison > 0)
            {
                node.Right = DeleteRecursive(node.Right, value);
            }
            else
            {
                _count--;
                
                if (node.Left == null) return node.Right;
                if (node.Right == null) return node.Left;

                var minRight = FindMin(node.Right);
                node.Value = minRight.Value;
                node.Right = DeleteRecursive(node.Right, minRight.Value);
                _count++; // Compensate for extra decrement
            }
            return node;
        }

        private BSTNode<T> FindMin(BSTNode<T> node)
        {
            while (node.Left != null)
                node = node.Left;
            return node;
        }

        public List<T> InOrderTraversal()
        {
            var result = new List<T>();
            InOrderRecursive(_root, result);
            return result;
        }

        private void InOrderRecursive(BSTNode<T> node, List<T> result)
        {
            if (node == null) return;
            InOrderRecursive(node.Left, result);
            result.Add(node.Value);
            InOrderRecursive(node.Right, result);
        }

        public int GetHeight()
        {
            return GetHeightRecursive(_root);
        }

        private int GetHeightRecursive(BSTNode<T> node)
        {
            if (node == null) return 0;
            return 1 + Math.Max(GetHeightRecursive(node.Left), GetHeightRecursive(node.Right));
        }
    }

    // HashMap Implementation
    public class CustomHashMap<TKey, TValue>
    {
        private class Entry
        {
            public TKey Key { get; set; }
            public TValue Value { get; set; }
            public Entry Next { get; set; }

            public Entry(TKey key, TValue value)
            {
                Key = key;
                Value = value;
            }
        }

        private Entry[] _buckets;
        private int _count;
        private const int InitialCapacity = 16;
        private const double LoadFactor = 0.75;

        public int Count => _count;

        public CustomHashMap(int capacity = InitialCapacity)
        {
            _buckets = new Entry[capacity];
        }

        private int GetBucketIndex(TKey key)
        {
            int hashCode = key.GetHashCode();
            return Math.Abs(hashCode % _buckets.Length);
        }

        public void Put(TKey key, TValue value)
        {
            if (_count >= _buckets.Length * LoadFactor)
                Resize();

            int index = GetBucketIndex(key);
            var entry = _buckets[index];

            // Check if key exists and update
            while (entry != null)
            {
                if (EqualityComparer<TKey>.Default.Equals(entry.Key, key))
                {
                    entry.Value = value;
                    return;
                }
                entry = entry.Next;
            }

            // Add new entry at the beginning
            var newEntry = new Entry(key, value)
            {
                Next = _buckets[index]
            };
            _buckets[index] = newEntry;
            _count++;
        }

        public bool TryGet(TKey key, out TValue value)
        {
            int index = GetBucketIndex(key);
            var entry = _buckets[index];

            while (entry != null)
            {
                if (EqualityComparer<TKey>.Default.Equals(entry.Key, key))
                {
                    value = entry.Value;
                    return true;
                }
                entry = entry.Next;
            }

            value = default;
            return false;
        }

        public TValue Get(TKey key)
        {
            if (TryGet(key, out TValue value))
                return value;
            throw new KeyNotFoundException($"Key not found: {key}");
        }

        public bool Remove(TKey key)
        {
            int index = GetBucketIndex(key);
            var entry = _buckets[index];
            Entry prev = null;

            while (entry != null)
            {
                if (EqualityComparer<TKey>.Default.Equals(entry.Key, key))
                {
                    if (prev == null)
                        _buckets[index] = entry.Next;
                    else
                        prev.Next = entry.Next;
                    
                    _count--;
                    return true;
                }
                prev = entry;
                entry = entry.Next;
            }
            return false;
        }

        public bool ContainsKey(TKey key)
        {
            return TryGet(key, out _);
        }

        private void Resize()
        {
            var oldBuckets = _buckets;
            _buckets = new Entry[oldBuckets.Length * 2];
            _count = 0;

            foreach (var bucket in oldBuckets)
            {
                var entry = bucket;
                while (entry != null)
                {
                    Put(entry.Key, entry.Value);
                    entry = entry.Next;
                }
            }
        }

        public List<TKey> Keys()
        {
            var keys = new List<TKey>();
            foreach (var bucket in _buckets)
            {
                var entry = bucket;
                while (entry != null)
                {
                    keys.Add(entry.Key);
                    entry = entry.Next;
                }
            }
            return keys;
        }
    }

    class Program
    {
        static void Main(string[] args)
        {
            Console.WriteLine("=== Data Structures Demo ===\n");

            // Test 1: Linked List
            Console.WriteLine("1. Custom Linked List:");
            var linkedList = new CustomLinkedList<int>();
            linkedList.AddLast(10);
            linkedList.AddLast(20);
            linkedList.AddLast(30);
            linkedList.AddFirst(5);
            
            Console.WriteLine($"  List: [{string.Join(", ", linkedList.ToList())}]");
            Console.WriteLine($"  Count: {linkedList.Count}");
            Console.WriteLine($"  Contains 20: {linkedList.Contains(20)}");
            
            linkedList.Remove(20);
            Console.WriteLine($"  After removing 20: [{string.Join(", ", linkedList.ToList())}]");
            
            linkedList.Reverse();
            Console.WriteLine($"  After reverse: [{string.Join(", ", linkedList.ToList())}]");

            // Test 2: Binary Search Tree
            Console.WriteLine("\n2. Binary Search Tree:");
            var bst = new BinarySearchTree<int>();
            var values = new[] { 50, 30, 70, 20, 40, 60, 80 };
            
            foreach (var val in values)
                bst.Insert(val);
            
            Console.WriteLine($"  Inserted: [{string.Join(", ", values)}]");
            Console.WriteLine($"  In-order traversal: [{string.Join(", ", bst.InOrderTraversal())}]");
            Console.WriteLine($"  Count: {bst.Count}");
            Console.WriteLine($"  Height: {bst.GetHeight()}");
            Console.WriteLine($"  Search 40: {bst.Search(40)}");
            Console.WriteLine($"  Search 100: {bst.Search(100)}");
            
            bst.Delete(30);
            Console.WriteLine($"  After deleting 30: [{string.Join(", ", bst.InOrderTraversal())}]");

            // Test 3: HashMap
            Console.WriteLine("\n3. Custom HashMap:");
            var hashMap = new CustomHashMap<string, int>();
            
            hashMap.Put("apple", 5);
            hashMap.Put("banana", 3);
            hashMap.Put("orange", 7);
            hashMap.Put("grape", 12);
            
            Console.WriteLine($"  Count: {hashMap.Count}");
            Console.WriteLine($"  Keys: [{string.Join(", ", hashMap.Keys())}]");
            Console.WriteLine($"  Get 'banana': {hashMap.Get("banana")}");
            Console.WriteLine($"  Contains 'apple': {hashMap.ContainsKey("apple")}");
            
            hashMap.Put("banana", 10);
            Console.WriteLine($"  Updated 'banana' to: {hashMap.Get("banana")}");
            
            hashMap.Remove("orange");
            Console.WriteLine($"  After removing 'orange': [{string.Join(", ", hashMap.Keys())}]");

            // Test 4: Performance comparison
            Console.WriteLine("\n4. Performance Comparison (10,000 operations):");
            int iterations = 10000;
            
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var ll = new CustomLinkedList<int>();
            for (int i = 0; i < iterations; i++)
                ll.AddLast(i);
            sw.Stop();
            Console.WriteLine($"  LinkedList Add: {sw.ElapsedMilliseconds}ms");
            
            sw.Restart();
            var tree = new BinarySearchTree<int>();
            for (int i = 0; i < iterations; i++)
                tree.Insert(i);
            sw.Stop();
            Console.WriteLine($"  BST Insert: {sw.ElapsedMilliseconds}ms");
            
            sw.Restart();
            var map = new CustomHashMap<int, int>();
            for (int i = 0; i < iterations; i++)
                map.Put(i, i);
            sw.Stop();
            Console.WriteLine($"  HashMap Put: {sw.ElapsedMilliseconds}ms");

            Console.WriteLine("\n=== Demo Complete ===");
        }
    }
}
