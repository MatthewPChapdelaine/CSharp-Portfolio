// Compile: csc /out:SortingAlgorithms.exe SortingAlgorithms.cs
// Run: ./SortingAlgorithms.exe
// Or with dotnet: dotnet run SortingAlgorithms.cs

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

namespace IntermediateCSharp
{
    public static class SortingAlgorithms
    {
        // QuickSort - Average O(n log n), Worst O(n²)
        public static void QuickSort<T>(T[] array, int left, int right) where T : IComparable<T>
        {
            if (left < right)
            {
                int pivotIndex = Partition(array, left, right);
                QuickSort(array, left, pivotIndex - 1);
                QuickSort(array, pivotIndex + 1, right);
            }
        }

        private static int Partition<T>(T[] array, int left, int right) where T : IComparable<T>
        {
            T pivot = array[right];
            int i = left - 1;

            for (int j = left; j < right; j++)
            {
                if (array[j].CompareTo(pivot) <= 0)
                {
                    i++;
                    Swap(array, i, j);
                }
            }

            Swap(array, i + 1, right);
            return i + 1;
        }

        // MergeSort - O(n log n) in all cases
        public static void MergeSort<T>(T[] array, int left, int right) where T : IComparable<T>
        {
            if (left < right)
            {
                int middle = left + (right - left) / 2;
                MergeSort(array, left, middle);
                MergeSort(array, middle + 1, right);
                Merge(array, left, middle, right);
            }
        }

        private static void Merge<T>(T[] array, int left, int middle, int right) where T : IComparable<T>
        {
            int leftSize = middle - left + 1;
            int rightSize = right - middle;

            T[] leftArray = new T[leftSize];
            T[] rightArray = new T[rightSize];

            Array.Copy(array, left, leftArray, 0, leftSize);
            Array.Copy(array, middle + 1, rightArray, 0, rightSize);

            int i = 0, j = 0, k = left;

            while (i < leftSize && j < rightSize)
            {
                if (leftArray[i].CompareTo(rightArray[j]) <= 0)
                {
                    array[k] = leftArray[i];
                    i++;
                }
                else
                {
                    array[k] = rightArray[j];
                    j++;
                }
                k++;
            }

            while (i < leftSize)
            {
                array[k] = leftArray[i];
                i++;
                k++;
            }

            while (j < rightSize)
            {
                array[k] = rightArray[j];
                j++;
                k++;
            }
        }

        // BubbleSort - O(n²) in average and worst case
        public static void BubbleSort<T>(T[] array) where T : IComparable<T>
        {
            int n = array.Length;
            bool swapped;

            for (int i = 0; i < n - 1; i++)
            {
                swapped = false;

                for (int j = 0; j < n - i - 1; j++)
                {
                    if (array[j].CompareTo(array[j + 1]) > 0)
                    {
                        Swap(array, j, j + 1);
                        swapped = true;
                    }
                }

                if (!swapped)
                    break;
            }
        }

        // HeapSort - O(n log n) in all cases
        public static void HeapSort<T>(T[] array) where T : IComparable<T>
        {
            int n = array.Length;

            for (int i = n / 2 - 1; i >= 0; i--)
                Heapify(array, n, i);

            for (int i = n - 1; i > 0; i--)
            {
                Swap(array, 0, i);
                Heapify(array, i, 0);
            }
        }

        private static void Heapify<T>(T[] array, int n, int i) where T : IComparable<T>
        {
            int largest = i;
            int left = 2 * i + 1;
            int right = 2 * i + 2;

            if (left < n && array[left].CompareTo(array[largest]) > 0)
                largest = left;

            if (right < n && array[right].CompareTo(array[largest]) > 0)
                largest = right;

            if (largest != i)
            {
                Swap(array, i, largest);
                Heapify(array, n, largest);
            }
        }

        // InsertionSort - O(n²) average, O(n) best case
        public static void InsertionSort<T>(T[] array) where T : IComparable<T>
        {
            for (int i = 1; i < array.Length; i++)
            {
                T key = array[i];
                int j = i - 1;

                while (j >= 0 && array[j].CompareTo(key) > 0)
                {
                    array[j + 1] = array[j];
                    j--;
                }

                array[j + 1] = key;
            }
        }

        // SelectionSort - O(n²) in all cases
        public static void SelectionSort<T>(T[] array) where T : IComparable<T>
        {
            int n = array.Length;

            for (int i = 0; i < n - 1; i++)
            {
                int minIndex = i;

                for (int j = i + 1; j < n; j++)
                {
                    if (array[j].CompareTo(array[minIndex]) < 0)
                        minIndex = j;
                }

                if (minIndex != i)
                    Swap(array, i, minIndex);
            }
        }

        private static void Swap<T>(T[] array, int i, int j)
        {
            T temp = array[i];
            array[i] = array[j];
            array[j] = temp;
        }

        public static bool IsSorted<T>(T[] array) where T : IComparable<T>
        {
            for (int i = 0; i < array.Length - 1; i++)
            {
                if (array[i].CompareTo(array[i + 1]) > 0)
                    return false;
            }
            return true;
        }
    }

    public class SortingBenchmark
    {
        public string AlgorithmName { get; set; }
        public long TimeMs { get; set; }
        public bool Success { get; set; }
        public int ArraySize { get; set; }
    }

    public class SortingPerformanceTester
    {
        public static List<SortingBenchmark> BenchmarkAll(int[] testData)
        {
            var results = new List<SortingBenchmark>();

            // Test QuickSort
            results.Add(BenchmarkSort("QuickSort", testData, arr =>
                SortingAlgorithms.QuickSort(arr, 0, arr.Length - 1)));

            // Test MergeSort
            results.Add(BenchmarkSort("MergeSort", testData, arr =>
                SortingAlgorithms.MergeSort(arr, 0, arr.Length - 1)));

            // Test HeapSort
            results.Add(BenchmarkSort("HeapSort", testData, arr =>
                SortingAlgorithms.HeapSort(arr)));

            // Test InsertionSort (skip for large arrays)
            if (testData.Length <= 10000)
            {
                results.Add(BenchmarkSort("InsertionSort", testData, arr =>
                    SortingAlgorithms.InsertionSort(arr)));
            }

            // Test SelectionSort (skip for large arrays)
            if (testData.Length <= 10000)
            {
                results.Add(BenchmarkSort("SelectionSort", testData, arr =>
                    SortingAlgorithms.SelectionSort(arr)));
            }

            // Test BubbleSort (skip for large arrays)
            if (testData.Length <= 10000)
            {
                results.Add(BenchmarkSort("BubbleSort", testData, arr =>
                    SortingAlgorithms.BubbleSort(arr)));
            }

            return results;
        }

        private static SortingBenchmark BenchmarkSort(string name, int[] originalData, Action<int[]> sortAction)
        {
            var data = (int[])originalData.Clone();
            var sw = Stopwatch.StartNew();

            try
            {
                sortAction(data);
                sw.Stop();

                return new SortingBenchmark
                {
                    AlgorithmName = name,
                    TimeMs = sw.ElapsedMilliseconds,
                    Success = SortingAlgorithms.IsSorted(data),
                    ArraySize = data.Length
                };
            }
            catch (Exception ex)
            {
                sw.Stop();
                return new SortingBenchmark
                {
                    AlgorithmName = name,
                    TimeMs = sw.ElapsedMilliseconds,
                    Success = false,
                    ArraySize = data.Length
                };
            }
        }

        public static void PrintResults(List<SortingBenchmark> results)
        {
            Console.WriteLine($"\n{"Algorithm",-15} {"Time (ms)",12} {"Status",10}");
            Console.WriteLine(new string('-', 40));

            var sortedResults = results.OrderBy(r => r.TimeMs).ToList();

            foreach (var result in sortedResults)
            {
                string status = result.Success ? "✓" : "✗";
                Console.WriteLine($"{result.AlgorithmName,-15} {result.TimeMs,12} {status,10}");
            }

            if (results.Any(r => r.Success))
            {
                var fastest = sortedResults.First(r => r.Success);
                Console.WriteLine($"\nFastest: {fastest.AlgorithmName} ({fastest.TimeMs}ms)");
            }
        }
    }

    class Program
    {
        static void Main(string[] args)
        {
            Console.WriteLine("=== Sorting Algorithms Demo ===\n");

            // Test 1: Small array demonstration
            Console.WriteLine("1. Small Array Test (20 elements):");
            int[] smallArray = { 64, 34, 25, 12, 22, 11, 90, 88, 45, 50, 33, 17, 29, 71, 62, 85, 5, 3, 99, 1 };
            Console.WriteLine($"Original: [{string.Join(", ", smallArray)}]");

            var testArray = (int[])smallArray.Clone();
            SortingAlgorithms.QuickSort(testArray, 0, testArray.Length - 1);
            Console.WriteLine($"Sorted:   [{string.Join(", ", testArray)}]");
            Console.WriteLine($"Is sorted: {SortingAlgorithms.IsSorted(testArray)}");

            // Test 2: Compare all algorithms on small dataset
            Console.WriteLine("\n2. Performance Comparison - Small Dataset (1,000 elements):");
            var smallData = GenerateRandomArray(1000, 0, 10000);
            var smallResults = SortingPerformanceTester.BenchmarkAll(smallData);
            SortingPerformanceTester.PrintResults(smallResults);

            // Test 3: Compare efficient algorithms on medium dataset
            Console.WriteLine("\n3. Performance Comparison - Medium Dataset (10,000 elements):");
            var mediumData = GenerateRandomArray(10000, 0, 100000);
            var mediumResults = SortingPerformanceTester.BenchmarkAll(mediumData);
            SortingPerformanceTester.PrintResults(mediumResults);

            // Test 4: Large dataset (only efficient algorithms)
            Console.WriteLine("\n4. Performance Comparison - Large Dataset (100,000 elements):");
            var largeData = GenerateRandomArray(100000, 0, 1000000);
            var largeResults = SortingPerformanceTester.BenchmarkAll(largeData);
            SortingPerformanceTester.PrintResults(largeResults);

            // Test 5: Different data patterns
            Console.WriteLine("\n5. Special Cases (10,000 elements):");
            
            Console.WriteLine("\n  a) Already Sorted:");
            var sortedData = Enumerable.Range(1, 10000).ToArray();
            var sortedResults = SortingPerformanceTester.BenchmarkAll(sortedData);
            SortingPerformanceTester.PrintResults(sortedResults);

            Console.WriteLine("\n  b) Reverse Sorted:");
            var reverseData = Enumerable.Range(1, 10000).Reverse().ToArray();
            var reverseResults = SortingPerformanceTester.BenchmarkAll(reverseData);
            SortingPerformanceTester.PrintResults(reverseResults);

            Console.WriteLine("\n  c) All Same Values:");
            var sameData = Enumerable.Repeat(42, 10000).ToArray();
            var sameResults = SortingPerformanceTester.BenchmarkAll(sameData);
            SortingPerformanceTester.PrintResults(sameResults);

            // Test 6: Individual algorithm demonstrations
            Console.WriteLine("\n6. Individual Algorithm Demonstrations:");
            
            var demo = new[] { 5, 2, 8, 1, 9, 3, 7 };
            Console.WriteLine($"\nOriginal array: [{string.Join(", ", demo)}]");

            var bubbleDemo = (int[])demo.Clone();
            SortingAlgorithms.BubbleSort(bubbleDemo);
            Console.WriteLine($"BubbleSort:     [{string.Join(", ", bubbleDemo)}]");

            var insertionDemo = (int[])demo.Clone();
            SortingAlgorithms.InsertionSort(insertionDemo);
            Console.WriteLine($"InsertionSort:  [{string.Join(", ", insertionDemo)}]");

            var selectionDemo = (int[])demo.Clone();
            SortingAlgorithms.SelectionSort(selectionDemo);
            Console.WriteLine($"SelectionSort:  [{string.Join(", ", selectionDemo)}]");

            var heapDemo = (int[])demo.Clone();
            SortingAlgorithms.HeapSort(heapDemo);
            Console.WriteLine($"HeapSort:       [{string.Join(", ", heapDemo)}]");

            Console.WriteLine("\n=== Demo Complete ===");
        }

        static int[] GenerateRandomArray(int size, int min, int max)
        {
            var random = new Random(42); // Fixed seed for reproducibility
            var array = new int[size];
            for (int i = 0; i < size; i++)
            {
                array[i] = random.Next(min, max);
            }
            return array;
        }
    }
}
