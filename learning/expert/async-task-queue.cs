// Production-Grade Async Task Queue System
// Priority queue, worker pool, retry logic, dead-letter queue, persistence

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace AsyncTaskQueue
{
    // ===== TASK DEFINITIONS =====
    public enum TaskStatus
    {
        Pending,
        Running,
        Completed,
        Failed,
        Retrying,
        DeadLettered
    }

    public enum TaskPriority
    {
        Low = 0,
        Normal = 1,
        High = 2,
        Critical = 3
    }

    public class QueueTask
    {
        public string Id { get; set; }
        public string Type { get; set; }
        public Dictionary<string, object> Payload { get; set; }
        public TaskPriority Priority { get; set; }
        public TaskStatus Status { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? StartedAt { get; set; }
        public DateTime? CompletedAt { get; set; }
        public int Attempts { get; set; }
        public int MaxRetries { get; set; }
        public string Error { get; set; }
        public DateTime? NextRetryAt { get; set; }

        public QueueTask(string type, Dictionary<string, object> payload, 
            TaskPriority priority = TaskPriority.Normal, int maxRetries = 3)
        {
            Id = Guid.NewGuid().ToString();
            Type = type;
            Payload = payload ?? new Dictionary<string, object>();
            Priority = priority;
            Status = TaskStatus.Pending;
            CreatedAt = DateTime.UtcNow;
            Attempts = 0;
            MaxRetries = maxRetries;
        }
    }

    // ===== TASK RESULT =====
    public class TaskResult
    {
        public bool Success { get; set; }
        public object Data { get; set; }
        public string Error { get; set; }

        public static TaskResult Ok(object data = null) => new TaskResult { Success = true, Data = data };
        public static TaskResult Fail(string error) => new TaskResult { Success = false, Error = error };
    }

    // ===== TASK HANDLER =====
    public interface ITaskHandler
    {
        Task<TaskResult> Execute(QueueTask task);
    }

    // ===== PERSISTENCE LAYER =====
    public class PersistenceManager
    {
        private readonly string _storagePath;
        private readonly object _lock = new();

        public PersistenceManager(string storagePath = "task_queue_data")
        {
            _storagePath = storagePath;
            Directory.CreateDirectory(_storagePath);
        }

        public void SaveTask(QueueTask task)
        {
            lock (_lock)
            {
                string filePath = Path.Combine(_storagePath, $"{task.Id}.json");
                string json = JsonSerializer.Serialize(task, new JsonSerializerOptions 
                { 
                    WriteIndented = true 
                });
                File.WriteAllText(filePath, json);
            }
        }

        public void DeleteTask(string taskId)
        {
            lock (_lock)
            {
                string filePath = Path.Combine(_storagePath, $"{taskId}.json");
                if (File.Exists(filePath))
                    File.Delete(filePath);
            }
        }

        public List<QueueTask> LoadAllTasks()
        {
            lock (_lock)
            {
                var tasks = new List<QueueTask>();
                
                foreach (var file in Directory.GetFiles(_storagePath, "*.json"))
                {
                    try
                    {
                        string json = File.ReadAllText(file);
                        var task = JsonSerializer.Deserialize<QueueTask>(json);
                        if (task != null)
                            tasks.Add(task);
                    }
                    catch
                    {
                        // Skip corrupted files
                    }
                }
                
                return tasks;
            }
        }

        public void Clear()
        {
            lock (_lock)
            {
                foreach (var file in Directory.GetFiles(_storagePath, "*.json"))
                {
                    File.Delete(file);
                }
            }
        }
    }

    // ===== METRICS =====
    public class QueueMetrics
    {
        private long _tasksEnqueued = 0;
        private long _tasksCompleted = 0;
        private long _tasksFailed = 0;
        private long _tasksRetried = 0;
        private long _tasksDeadLettered = 0;
        private readonly object _lock = new();

        public void IncrementEnqueued() => Interlocked.Increment(ref _tasksEnqueued);
        public void IncrementCompleted() => Interlocked.Increment(ref _tasksCompleted);
        public void IncrementFailed() => Interlocked.Increment(ref _tasksFailed);
        public void IncrementRetried() => Interlocked.Increment(ref _tasksRetried);
        public void IncrementDeadLettered() => Interlocked.Increment(ref _tasksDeadLettered);

        public long TasksEnqueued => _tasksEnqueued;
        public long TasksCompleted => _tasksCompleted;
        public long TasksFailed => _tasksFailed;
        public long TasksRetried => _tasksRetried;
        public long TasksDeadLettered => _tasksDeadLettered;
        public long TasksPending => _tasksEnqueued - _tasksCompleted - _tasksFailed - _tasksDeadLettered;

        public void PrintMetrics()
        {
            Console.WriteLine("\n========== QUEUE METRICS ==========");
            Console.WriteLine($"Enqueued:      {TasksEnqueued}");
            Console.WriteLine($"Completed:     {TasksCompleted}");
            Console.WriteLine($"Failed:        {TasksFailed}");
            Console.WriteLine($"Retried:       {TasksRetried}");
            Console.WriteLine($"Dead-Letter:   {TasksDeadLettered}");
            Console.WriteLine($"Pending:       {TasksPending}");
            Console.WriteLine("===================================\n");
        }
    }

    // ===== PRIORITY QUEUE =====
    public class PriorityQueue<T>
    {
        private readonly SortedDictionary<int, Queue<T>> _queues = new();
        private readonly object _lock = new();
        private int _count = 0;

        public void Enqueue(T item, int priority)
        {
            lock (_lock)
            {
                if (!_queues.ContainsKey(priority))
                    _queues[priority] = new Queue<T>();
                
                _queues[priority].Enqueue(item);
                _count++;
            }
        }

        public bool TryDequeue(out T item)
        {
            lock (_lock)
            {
                item = default;
                
                foreach (var priority in _queues.Keys.OrderByDescending(k => k))
                {
                    if (_queues[priority].Count > 0)
                    {
                        item = _queues[priority].Dequeue();
                        _count--;
                        return true;
                    }
                }
                
                return false;
            }
        }

        public int Count
        {
            get
            {
                lock (_lock)
                {
                    return _count;
                }
            }
        }
    }

    // ===== TASK QUEUE =====
    public class TaskQueue
    {
        private readonly PriorityQueue<QueueTask> _pendingQueue = new();
        private readonly ConcurrentDictionary<string, QueueTask> _runningTasks = new();
        private readonly ConcurrentQueue<QueueTask> _retryQueue = new();
        private readonly ConcurrentQueue<QueueTask> _deadLetterQueue = new();
        private readonly Dictionary<string, ITaskHandler> _handlers = new();
        private readonly List<Worker> _workers = new();
        private readonly PersistenceManager _persistence;
        private readonly QueueMetrics _metrics = new();
        private readonly CancellationTokenSource _cts = new();
        private readonly int _workerCount;
        private readonly SemaphoreSlim _taskAvailable = new(0);

        public TaskQueue(int workerCount = 4, bool enablePersistence = true)
        {
            _workerCount = workerCount;
            _persistence = enablePersistence ? new PersistenceManager() : null;
            
            // Load persisted tasks
            if (_persistence != null)
            {
                var savedTasks = _persistence.LoadAllTasks();
                foreach (var task in savedTasks)
                {
                    if (task.Status == TaskStatus.Pending || task.Status == TaskStatus.Retrying)
                    {
                        _pendingQueue.Enqueue(task, (int)task.Priority);
                    }
                }
                Console.WriteLine($"Loaded {savedTasks.Count} persisted tasks");
            }
        }

        public void RegisterHandler(string taskType, ITaskHandler handler)
        {
            _handlers[taskType] = handler;
        }

        public void Start()
        {
            Console.WriteLine($"Starting task queue with {_workerCount} workers...");
            
            for (int i = 0; i < _workerCount; i++)
            {
                var worker = new Worker(i, this);
                _workers.Add(worker);
                worker.Start(_cts.Token);
            }
            
            // Start retry processor
            Task.Run(() => ProcessRetries(_cts.Token));
            
            Console.WriteLine("Task queue started");
        }

        public void Stop()
        {
            Console.WriteLine("Stopping task queue...");
            _cts.Cancel();
            
            // Wait for workers to finish current tasks
            Thread.Sleep(1000);
            
            Console.WriteLine("Task queue stopped");
            _metrics.PrintMetrics();
        }

        public string Enqueue(string taskType, Dictionary<string, object> payload, 
            TaskPriority priority = TaskPriority.Normal, int maxRetries = 3)
        {
            var task = new QueueTask(taskType, payload, priority, maxRetries);
            
            _pendingQueue.Enqueue(task, (int)priority);
            _metrics.IncrementEnqueued();
            
            if (_persistence != null)
                _persistence.SaveTask(task);
            
            _taskAvailable.Release();
            
            return task.Id;
        }

        internal async Task<QueueTask> DequeueAsync(CancellationToken token)
        {
            await _taskAvailable.WaitAsync(token);
            
            if (_pendingQueue.TryDequeue(out QueueTask task))
            {
                task.Status = TaskStatus.Running;
                task.StartedAt = DateTime.UtcNow;
                task.Attempts++;
                
                _runningTasks[task.Id] = task;
                
                if (_persistence != null)
                    _persistence.SaveTask(task);
                
                return task;
            }
            
            return null;
        }

        internal async Task<TaskResult> ExecuteTask(QueueTask task)
        {
            if (!_handlers.ContainsKey(task.Type))
            {
                return TaskResult.Fail($"No handler registered for task type: {task.Type}");
            }
            
            try
            {
                var handler = _handlers[task.Type];
                return await handler.Execute(task);
            }
            catch (Exception ex)
            {
                return TaskResult.Fail($"Handler exception: {ex.Message}");
            }
        }

        internal void CompleteTask(QueueTask task, TaskResult result)
        {
            _runningTasks.TryRemove(task.Id, out _);
            
            if (result.Success)
            {
                task.Status = TaskStatus.Completed;
                task.CompletedAt = DateTime.UtcNow;
                _metrics.IncrementCompleted();
                
                if (_persistence != null)
                    _persistence.DeleteTask(task.Id);
            }
            else
            {
                task.Error = result.Error;
                
                if (task.Attempts < task.MaxRetries)
                {
                    // Schedule retry with exponential backoff
                    int delaySeconds = (int)Math.Pow(2, task.Attempts);
                    task.NextRetryAt = DateTime.UtcNow.AddSeconds(delaySeconds);
                    task.Status = TaskStatus.Retrying;
                    
                    _retryQueue.Enqueue(task);
                    _metrics.IncrementRetried();
                    
                    if (_persistence != null)
                        _persistence.SaveTask(task);
                }
                else
                {
                    // Move to dead-letter queue
                    task.Status = TaskStatus.DeadLettered;
                    task.CompletedAt = DateTime.UtcNow;
                    
                    _deadLetterQueue.Enqueue(task);
                    _metrics.IncrementFailed();
                    _metrics.IncrementDeadLettered();
                    
                    if (_persistence != null)
                        _persistence.SaveTask(task);
                }
            }
        }

        private async Task ProcessRetries(CancellationToken token)
        {
            while (!token.IsCancellationRequested)
            {
                try
                {
                    if (_retryQueue.TryPeek(out QueueTask task))
                    {
                        if (task.NextRetryAt <= DateTime.UtcNow)
                        {
                            _retryQueue.TryDequeue(out task);
                            
                            task.Status = TaskStatus.Pending;
                            _pendingQueue.Enqueue(task, (int)task.Priority);
                            _taskAvailable.Release();
                            
                            if (_persistence != null)
                                _persistence.SaveTask(task);
                        }
                    }
                    
                    await Task.Delay(100, token);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
        }

        public QueueMetrics GetMetrics() => _metrics;

        public List<QueueTask> GetDeadLetterQueue()
        {
            return _deadLetterQueue.ToList();
        }
    }

    // ===== WORKER =====
    public class Worker
    {
        private readonly int _id;
        private readonly TaskQueue _queue;

        public Worker(int id, TaskQueue queue)
        {
            _id = id;
            _queue = queue;
        }

        public void Start(CancellationToken token)
        {
            Task.Run(async () => await Run(token), token);
        }

        private async Task Run(CancellationToken token)
        {
            Console.WriteLine($"Worker {_id} started");
            
            while (!token.IsCancellationRequested)
            {
                try
                {
                    var task = await _queue.DequeueAsync(token);
                    
                    if (task != null)
                    {
                        Console.WriteLine($"[Worker {_id}] Processing task {task.Id} ({task.Type}) - Attempt {task.Attempts}");
                        
                        var result = await _queue.ExecuteTask(task);
                        
                        if (result.Success)
                        {
                            Console.WriteLine($"[Worker {_id}] ✓ Task {task.Id} completed successfully");
                        }
                        else
                        {
                            Console.WriteLine($"[Worker {_id}] ✗ Task {task.Id} failed: {result.Error}");
                        }
                        
                        _queue.CompleteTask(task, result);
                    }
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[Worker {_id}] Error: {ex.Message}");
                }
            }
            
            Console.WriteLine($"Worker {_id} stopped");
        }
    }

    // ===== SAMPLE TASK HANDLERS =====
    public class EmailTaskHandler : ITaskHandler
    {
        private readonly Random _random = new();

        public async Task<TaskResult> Execute(QueueTask task)
        {
            await Task.Delay(100); // Simulate work
            
            string to = task.Payload.GetValueOrDefault("to", "").ToString();
            string subject = task.Payload.GetValueOrDefault("subject", "").ToString();
            
            // Simulate 20% failure rate
            if (_random.NextDouble() < 0.2)
            {
                return TaskResult.Fail("SMTP connection timeout");
            }
            
            return TaskResult.Ok(new { sent = true, to, subject });
        }
    }

    public class DataProcessingTaskHandler : ITaskHandler
    {
        public async Task<TaskResult> Execute(QueueTask task)
        {
            await Task.Delay(200); // Simulate heavier work
            
            int recordCount = Convert.ToInt32(task.Payload.GetValueOrDefault("recordCount", 0));
            
            // Process records
            int processed = 0;
            for (int i = 0; i < recordCount; i++)
            {
                processed++;
                await Task.Delay(10);
            }
            
            return TaskResult.Ok(new { processed });
        }
    }

    public class ReportGenerationTaskHandler : ITaskHandler
    {
        public async Task<TaskResult> Execute(QueueTask task)
        {
            await Task.Delay(500); // Simulate long-running task
            
            string reportType = task.Payload.GetValueOrDefault("reportType", "").ToString();
            
            return TaskResult.Ok(new { report = $"{reportType}_report.pdf" });
        }
    }

    // ===== MAIN PROGRAM =====
    class Program
    {
        static async Task Main(string[] args)
        {
            Console.WriteLine("=== Async Task Queue System ===\n");
            
            // Create queue with 4 workers
            var queue = new TaskQueue(workerCount: 4, enablePersistence: true);
            
            // Register handlers
            queue.RegisterHandler("email", new EmailTaskHandler());
            queue.RegisterHandler("data_processing", new DataProcessingTaskHandler());
            queue.RegisterHandler("report_generation", new ReportGenerationTaskHandler());
            
            // Start queue
            queue.Start();
            
            await Task.Delay(1000);
            
            // Enqueue various tasks with different priorities
            Console.WriteLine("\n=== Enqueueing Tasks ===\n");
            
            // Critical priority email
            queue.Enqueue("email", new Dictionary<string, object>
            {
                {"to", "admin@example.com"},
                {"subject", "URGENT: System Alert"}
            }, TaskPriority.Critical);
            
            // Normal priority tasks
            for (int i = 0; i < 10; i++)
            {
                queue.Enqueue("email", new Dictionary<string, object>
                {
                    {"to", $"user{i}@example.com"},
                    {"subject", $"Newsletter {i}"}
                }, TaskPriority.Normal, maxRetries: 2);
            }
            
            // Data processing tasks
            queue.Enqueue("data_processing", new Dictionary<string, object>
            {
                {"recordCount", 10}
            }, TaskPriority.High);
            
            // Report generation
            queue.Enqueue("report_generation", new Dictionary<string, object>
            {
                {"reportType", "monthly_sales"}
            }, TaskPriority.Low);
            
            // Wait for tasks to process
            await Task.Delay(5000);
            
            // Show metrics
            queue.GetMetrics().PrintMetrics();
            
            // Show dead-letter queue
            var deadLetters = queue.GetDeadLetterQueue();
            if (deadLetters.Count > 0)
            {
                Console.WriteLine("\n========== DEAD-LETTER QUEUE ==========");
                foreach (var task in deadLetters)
                {
                    Console.WriteLine($"Task {task.Id} ({task.Type}): {task.Error}");
                }
                Console.WriteLine("=======================================\n");
            }
            
            Console.WriteLine("\nPress Enter to stop queue...");
            Console.ReadLine();
            
            queue.Stop();
        }
    }
}
