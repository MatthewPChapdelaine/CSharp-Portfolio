// Real-Time Stream Processing Pipeline
// Features: Window operations, aggregations, transformations, backpressure, metrics

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace StreamProcessing
{
    // ===== STREAM EVENT =====
    public class StreamEvent<T>
    {
        public T Data { get; set; }
        public DateTime Timestamp { get; set; }
        public Dictionary<string, object> Metadata { get; set; }

        public StreamEvent(T data, DateTime? timestamp = null)
        {
            Data = data;
            Timestamp = timestamp ?? DateTime.UtcNow;
            Metadata = new Dictionary<string, object>();
        }
    }

    // ===== STREAM METRICS =====
    public class StreamMetrics
    {
        private long _eventsProcessed = 0;
        private long _eventsDropped = 0;
        private long _errorsCount = 0;
        private readonly Stopwatch _uptime = Stopwatch.StartNew();
        private readonly ConcurrentQueue<double> _latencies = new();
        private readonly int _maxLatencySamples = 1000;

        public void RecordEvent() => Interlocked.Increment(ref _eventsProcessed);
        public void RecordDrop() => Interlocked.Increment(ref _eventsDropped);
        public void RecordError() => Interlocked.Increment(ref _errorsCount);

        public void RecordLatency(double milliseconds)
        {
            _latencies.Enqueue(milliseconds);
            while (_latencies.Count > _maxLatencySamples)
                _latencies.TryDequeue(out _);
        }

        public long EventsProcessed => _eventsProcessed;
        public long EventsDropped => _eventsDropped;
        public long ErrorsCount => _errorsCount;
        public TimeSpan Uptime => _uptime.Elapsed;

        public double ThroughputPerSecond => 
            _uptime.Elapsed.TotalSeconds > 0 ? _eventsProcessed / _uptime.Elapsed.TotalSeconds : 0;

        public double AverageLatency => _latencies.Count > 0 ? _latencies.Average() : 0;

        public double P95Latency
        {
            get
            {
                if (_latencies.Count == 0) return 0;
                var sorted = _latencies.OrderBy(x => x).ToList();
                int index = (int)(sorted.Count * 0.95);
                return sorted[Math.Min(index, sorted.Count - 1)];
            }
        }

        public void Print()
        {
            Console.WriteLine("\n========== STREAM METRICS ==========");
            Console.WriteLine($"Uptime:           {Uptime:hh\\:mm\\:ss}");
            Console.WriteLine($"Events Processed: {EventsProcessed}");
            Console.WriteLine($"Events Dropped:   {EventsDropped}");
            Console.WriteLine($"Errors:           {ErrorsCount}");
            Console.WriteLine($"Throughput:       {ThroughputPerSecond:F2} events/sec");
            Console.WriteLine($"Avg Latency:      {AverageLatency:F2} ms");
            Console.WriteLine($"P95 Latency:      {P95Latency:F2} ms");
            Console.WriteLine("====================================\n");
        }
    }

    // ===== BACKPRESSURE STRATEGY =====
    public enum BackpressureStrategy
    {
        Drop,      // Drop new events
        Block,     // Block until space available
        Buffer     // Use overflow buffer
    }

    // ===== STREAM OPERATOR =====
    public interface IStreamOperator<TIn, TOut>
    {
        Task<IEnumerable<StreamEvent<TOut>>> Process(StreamEvent<TIn> evt);
    }

    // ===== MAP OPERATOR =====
    public class MapOperator<TIn, TOut> : IStreamOperator<TIn, TOut>
    {
        private readonly Func<TIn, TOut> _mapper;

        public MapOperator(Func<TIn, TOut> mapper)
        {
            _mapper = mapper;
        }

        public Task<IEnumerable<StreamEvent<TOut>>> Process(StreamEvent<TIn> evt)
        {
            var result = new StreamEvent<TOut>(_mapper(evt.Data), evt.Timestamp);
            return Task.FromResult<IEnumerable<StreamEvent<TOut>>>(new[] { result });
        }
    }

    // ===== FILTER OPERATOR =====
    public class FilterOperator<T> : IStreamOperator<T, T>
    {
        private readonly Func<T, bool> _predicate;

        public FilterOperator(Func<T, bool> predicate)
        {
            _predicate = predicate;
        }

        public Task<IEnumerable<StreamEvent<T>>> Process(StreamEvent<T> evt)
        {
            if (_predicate(evt.Data))
                return Task.FromResult<IEnumerable<StreamEvent<T>>>(new[] { evt });
            return Task.FromResult<IEnumerable<StreamEvent<T>>>(Array.Empty<StreamEvent<T>>());
        }
    }

    // ===== WINDOW TYPES =====
    public enum WindowType
    {
        Tumbling,  // Fixed, non-overlapping windows
        Sliding,   // Overlapping windows
        Session    // Dynamic windows based on gaps
    }

    // ===== WINDOW OPERATOR =====
    public class WindowOperator<T> : IStreamOperator<T, List<T>>
    {
        private readonly TimeSpan _windowSize;
        private readonly TimeSpan _slideInterval;
        private readonly WindowType _windowType;
        private readonly List<StreamEvent<T>> _buffer = new();
        private DateTime _windowStart = DateTime.UtcNow;
        private readonly object _lock = new();

        public WindowOperator(TimeSpan windowSize, TimeSpan? slideInterval = null, 
            WindowType windowType = WindowType.Tumbling)
        {
            _windowSize = windowSize;
            _slideInterval = slideInterval ?? windowSize;
            _windowType = windowType;
        }

        public Task<IEnumerable<StreamEvent<List<T>>>> Process(StreamEvent<T> evt)
        {
            lock (_lock)
            {
                _buffer.Add(evt);
                
                var results = new List<StreamEvent<List<T>>>();
                
                // Check if window should emit
                if (evt.Timestamp >= _windowStart + _slideInterval)
                {
                    // Get events in current window
                    var windowEvents = _buffer
                        .Where(e => e.Timestamp >= _windowStart && 
                                  e.Timestamp < _windowStart + _windowSize)
                        .Select(e => e.Data)
                        .ToList();
                    
                    if (windowEvents.Count > 0)
                    {
                        results.Add(new StreamEvent<List<T>>(windowEvents, _windowStart));
                    }
                    
                    // Advance window
                    _windowStart += _slideInterval;
                    
                    // Clean old events
                    _buffer.RemoveAll(e => e.Timestamp < _windowStart);
                }
                
                return Task.FromResult<IEnumerable<StreamEvent<List<T>>>>(results);
            }
        }
    }

    // ===== AGGREGATION OPERATOR =====
    public class AggregationOperator<TIn, TOut> : IStreamOperator<List<TIn>, TOut>
    {
        private readonly Func<List<TIn>, TOut> _aggregator;

        public AggregationOperator(Func<List<TIn>, TOut> aggregator)
        {
            _aggregator = aggregator;
        }

        public Task<IEnumerable<StreamEvent<TOut>>> Process(StreamEvent<List<TIn>> evt)
        {
            var result = new StreamEvent<TOut>(_aggregator(evt.Data), evt.Timestamp);
            return Task.FromResult<IEnumerable<StreamEvent<TOut>>>(new[] { result });
        }
    }

    // ===== STREAM =====
    public class Stream<T>
    {
        protected readonly ConcurrentQueue<StreamEvent<T>> _queue = new();
        protected readonly StreamMetrics _metrics;
        protected readonly int _maxQueueSize;
        protected readonly BackpressureStrategy _backpressureStrategy;
        protected readonly SemaphoreSlim _backpressureSemaphore;

        public Stream(int maxQueueSize = 10000, BackpressureStrategy strategy = BackpressureStrategy.Drop)
        {
            _maxQueueSize = maxQueueSize;
            _backpressureStrategy = strategy;
            _metrics = new StreamMetrics();
            _backpressureSemaphore = new SemaphoreSlim(maxQueueSize, maxQueueSize);
        }

        protected Stream(StreamMetrics metrics, int maxQueueSize, BackpressureStrategy strategy)
        {
            _metrics = metrics;
            _maxQueueSize = maxQueueSize;
            _backpressureStrategy = strategy;
            _backpressureSemaphore = new SemaphoreSlim(maxQueueSize, maxQueueSize);
        }

        public virtual async Task<bool> Emit(T data)
        {
            return await Emit(new StreamEvent<T>(data));
        }

        public virtual async Task<bool> Emit(StreamEvent<T> evt)
        {
            if (_queue.Count >= _maxQueueSize)
            {
                switch (_backpressureStrategy)
                {
                    case BackpressureStrategy.Drop:
                        _metrics.RecordDrop();
                        return false;
                    
                    case BackpressureStrategy.Block:
                        await _backpressureSemaphore.WaitAsync();
                        break;
                    
                    case BackpressureStrategy.Buffer:
                        // Allow temporary overflow
                        break;
                }
            }
            
            _queue.Enqueue(evt);
            return true;
        }

        public bool TryDequeue(out StreamEvent<T> evt)
        {
            bool result = _queue.TryDequeue(out evt);
            if (result && _backpressureStrategy == BackpressureStrategy.Block)
            {
                _backpressureSemaphore.Release();
            }
            return result;
        }

        public StreamMetrics GetMetrics() => _metrics;

        public Stream<TOut> Map<TOut>(Func<T, TOut> mapper)
        {
            return Transform(new MapOperator<T, TOut>(mapper));
        }

        public Stream<T> Filter(Func<T, bool> predicate)
        {
            return Transform(new FilterOperator<T>(predicate));
        }

        public Stream<List<T>> Window(TimeSpan windowSize, TimeSpan? slideInterval = null,
            WindowType windowType = WindowType.Tumbling)
        {
            return Transform(new WindowOperator<T>(windowSize, slideInterval, windowType));
        }

        public Stream<TOut> Aggregate<TOut>(Func<List<T>, TOut> aggregator)
        {
            var windowStream = Window(TimeSpan.FromSeconds(1));
            return windowStream.Transform(new AggregationOperator<T, TOut>(aggregator));
        }

        public Stream<TOut> Transform<TOut>(IStreamOperator<T, TOut> op)
        {
            var outputStream = new Stream<TOut>(_metrics, _maxQueueSize, _backpressureStrategy);
            
            Task.Run(async () =>
            {
                while (true)
                {
                    if (TryDequeue(out StreamEvent<T> evt))
                    {
                        var sw = Stopwatch.StartNew();
                        
                        try
                        {
                            var results = await op.Process(evt);
                            
                            foreach (var result in results)
                            {
                                await outputStream.Emit(result);
                            }
                            
                            _metrics.RecordEvent();
                            _metrics.RecordLatency(sw.Elapsed.TotalMilliseconds);
                        }
                        catch (Exception ex)
                        {
                            _metrics.RecordError();
                            Console.WriteLine($"Stream processing error: {ex.Message}");
                        }
                    }
                    else
                    {
                        await Task.Delay(1);
                    }
                }
            });
            
            return outputStream;
        }

        public void Subscribe(Action<StreamEvent<T>> consumer)
        {
            Task.Run(async () =>
            {
                while (true)
                {
                    if (TryDequeue(out StreamEvent<T> evt))
                    {
                        try
                        {
                            consumer(evt);
                            _metrics.RecordEvent();
                        }
                        catch (Exception ex)
                        {
                            _metrics.RecordError();
                            Console.WriteLine($"Consumer error: {ex.Message}");
                        }
                    }
                    else
                    {
                        await Task.Delay(1);
                    }
                }
            });
        }
    }

    // ===== STREAM SOURCE =====
    public class StreamSource<T> : Stream<T>
    {
        public StreamSource(int maxQueueSize = 10000, BackpressureStrategy strategy = BackpressureStrategy.Drop)
            : base(maxQueueSize, strategy)
        {
        }
    }

    // ===== DATA MODELS FOR DEMO =====
    public class SensorReading
    {
        public string SensorId { get; set; }
        public double Temperature { get; set; }
        public double Humidity { get; set; }
        public DateTime Timestamp { get; set; }

        public override string ToString() =>
            $"Sensor {SensorId}: Temp={Temperature:F1}°C, Humidity={Humidity:F1}%";
    }

    public class Alert
    {
        public string Message { get; set; }
        public DateTime Timestamp { get; set; }

        public override string ToString() => $"[ALERT {Timestamp:HH:mm:ss}] {Message}";
    }

    public class Statistics
    {
        public int Count { get; set; }
        public double AvgTemperature { get; set; }
        public double AvgHumidity { get; set; }

        public override string ToString() =>
            $"Stats: Count={Count}, AvgTemp={AvgTemperature:F1}°C, AvgHumidity={AvgHumidity:F1}%";
    }

    // ===== MAIN PROGRAM =====
    class Program
    {
        static async Task Main(string[] args)
        {
            Console.WriteLine("=== Real-Time Stream Processing Pipeline ===\n");
            
            // Create source stream
            var sensorStream = new StreamSource<SensorReading>(
                maxQueueSize: 1000,
                strategy: BackpressureStrategy.Drop
            );

            // Pipeline 1: Filter high temperature and generate alerts
            var highTempStream = sensorStream
                .Filter(reading => reading.Temperature > 30)
                .Map(reading => new Alert
                {
                    Message = $"High temperature detected: {reading.Temperature:F1}°C from {reading.SensorId}",
                    Timestamp = reading.Timestamp
                });

            highTempStream.Subscribe(evt =>
            {
                Console.WriteLine($"  {evt.Data}");
            });

            // Pipeline 2: Windowed aggregations (5-second tumbling windows)
            var statsStream = sensorStream
                .Window(TimeSpan.FromSeconds(5))
                .Transform(new AggregationOperator<SensorReading, Statistics>(readings =>
                {
                    return new Statistics
                    {
                        Count = readings.Count,
                        AvgTemperature = readings.Average(r => r.Temperature),
                        AvgHumidity = readings.Average(r => r.Humidity)
                    };
                }));

            statsStream.Subscribe(evt =>
            {
                Console.WriteLine($"\n[WINDOW STATS] {evt.Data}\n");
            });

            // Simulate sensor data generation
            Console.WriteLine("Starting sensor data stream...\n");
            
            var random = new Random();
            var sensorIds = new[] { "S1", "S2", "S3", "S4", "S5" };
            
            var producerTask = Task.Run(async () =>
            {
                for (int i = 0; i < 100; i++)
                {
                    var reading = new SensorReading
                    {
                        SensorId = sensorIds[random.Next(sensorIds.Length)],
                        Temperature = 20 + random.NextDouble() * 20,
                        Humidity = 40 + random.NextDouble() * 40,
                        Timestamp = DateTime.UtcNow
                    };
                    
                    await sensorStream.Emit(reading);
                    
                    if (i % 10 == 0)
                    {
                        Console.WriteLine($"[SOURCE] Emitted {i + 1} events");
                    }
                    
                    await Task.Delay(100); // 10 events/second
                }
            });

            await producerTask;
            
            // Wait for pipeline to process remaining events
            await Task.Delay(6000);
            
            // Print metrics
            sensorStream.GetMetrics().Print();
            
            Console.WriteLine("\n=== Demo Complete ===");
        }
    }
}
