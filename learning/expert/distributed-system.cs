// Distributed Consensus System using Raft Algorithm
// Features: Leader election, log replication, failure detection

using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace DistributedSystem
{
    // ===== MESSAGE TYPES =====
    public enum MessageType
    {
        RequestVote,
        RequestVoteResponse,
        AppendEntries,
        AppendEntriesResponse,
        ClientRequest
    }

    public class Message
    {
        public MessageType Type { get; set; }
        public int Term { get; set; }
        public int SenderId { get; set; }
        public Dictionary<string, object> Data { get; set; } = new();

        public static Message RequestVote(int term, int candidateId, int lastLogIndex, int lastLogTerm)
        {
            return new Message
            {
                Type = MessageType.RequestVote,
                Term = term,
                SenderId = candidateId,
                Data = new Dictionary<string, object>
                {
                    {"lastLogIndex", lastLogIndex},
                    {"lastLogTerm", lastLogTerm}
                }
            };
        }

        public static Message RequestVoteResponse(int term, int voterId, bool voteGranted)
        {
            return new Message
            {
                Type = MessageType.RequestVoteResponse,
                Term = term,
                SenderId = voterId,
                Data = new Dictionary<string, object> {{"voteGranted", voteGranted}}
            };
        }

        public static Message AppendEntries(int term, int leaderId, int prevLogIndex, int prevLogTerm, 
            List<LogEntry> entries, int leaderCommit)
        {
            return new Message
            {
                Type = MessageType.AppendEntries,
                Term = term,
                SenderId = leaderId,
                Data = new Dictionary<string, object>
                {
                    {"prevLogIndex", prevLogIndex},
                    {"prevLogTerm", prevLogTerm},
                    {"entries", entries ?? new List<LogEntry>()},
                    {"leaderCommit", leaderCommit}
                }
            };
        }

        public static Message AppendEntriesResponse(int term, int followerId, bool success, int matchIndex)
        {
            return new Message
            {
                Type = MessageType.AppendEntriesResponse,
                Term = term,
                SenderId = followerId,
                Data = new Dictionary<string, object>
                {
                    {"success", success},
                    {"matchIndex", matchIndex}
                }
            };
        }
    }

    // ===== LOG ENTRY =====
    public class LogEntry
    {
        public int Term { get; set; }
        public int Index { get; set; }
        public string Command { get; set; }

        public LogEntry(int term, int index, string command)
        {
            Term = term;
            Index = index;
            Command = command;
        }

        public override string ToString() => $"[T{Term}:I{Index}] {Command}";
    }

    // ===== NODE STATE =====
    public enum NodeState
    {
        Follower,
        Candidate,
        Leader
    }

    // ===== RAFT NODE =====
    public class RaftNode
    {
        private readonly int _id;
        private readonly List<NodeInfo> _peers;
        private readonly Random _random = new();
        
        // Persistent state
        private int _currentTerm = 0;
        private int? _votedFor = null;
        private List<LogEntry> _log = new();
        
        // Volatile state
        private int _commitIndex = 0;
        private int _lastApplied = 0;
        private NodeState _state = NodeState.Follower;
        private DateTime _lastHeartbeat = DateTime.Now;
        
        // Leader state
        private Dictionary<int, int> _nextIndex = new();
        private Dictionary<int, int> _matchIndex = new();
        
        // Configuration
        private readonly int _electionTimeoutMin = 150;
        private readonly int _electionTimeoutMax = 300;
        private readonly int _heartbeatInterval = 50;
        
        private int _leaderId = -1;
        private readonly object _lock = new();
        private CancellationTokenSource _cts;
        
        // Network
        private UdpClient _udpClient;
        private readonly int _port;

        public RaftNode(int id, int port, List<NodeInfo> peers)
        {
            _id = id;
            _port = port;
            _peers = peers;
            _log.Add(new LogEntry(0, 0, "INIT")); // Dummy entry at index 0
        }

        public int Id => _id;
        public NodeState State => _state;
        public int CurrentTerm => _currentTerm;
        public int LeaderId => _leaderId;
        public int LogCount => _log.Count;
        public int CommitIndex => _commitIndex;

        public void Start()
        {
            _cts = new CancellationTokenSource();
            _udpClient = new UdpClient(_port);
            
            Task.Run(() => ReceiveMessages(_cts.Token));
            Task.Run(() => RunStateMachine(_cts.Token));
            
            Log($"Node started on port {_port}");
        }

        public void Stop()
        {
            _cts?.Cancel();
            _udpClient?.Close();
            Log("Node stopped");
        }

        private async Task ReceiveMessages(CancellationToken token)
        {
            while (!token.IsCancellationRequested)
            {
                try
                {
                    var result = await _udpClient.ReceiveAsync();
                    string json = Encoding.UTF8.GetString(result.Buffer);
                    var message = JsonSerializer.Deserialize<Message>(json);
                    
                    if (message != null)
                    {
                        await HandleMessage(message);
                    }
                }
                catch (Exception ex) when (token.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    // Network errors are expected
                }
            }
        }

        private async Task RunStateMachine(CancellationToken token)
        {
            while (!token.IsCancellationRequested)
            {
                lock (_lock)
                {
                    switch (_state)
                    {
                        case NodeState.Follower:
                            if (ElectionTimeoutElapsed())
                            {
                                BecomeCandidate();
                            }
                            break;
                        
                        case NodeState.Candidate:
                            if (ElectionTimeoutElapsed())
                            {
                                StartElection();
                            }
                            break;
                        
                        case NodeState.Leader:
                            SendHeartbeats();
                            break;
                    }
                }
                
                await Task.Delay(10, token);
            }
        }

        private bool ElectionTimeoutElapsed()
        {
            int timeout = _random.Next(_electionTimeoutMin, _electionTimeoutMax);
            return (DateTime.Now - _lastHeartbeat).TotalMilliseconds > timeout;
        }

        private void BecomeCandidate()
        {
            _state = NodeState.Candidate;
            _currentTerm++;
            _votedFor = _id;
            _lastHeartbeat = DateTime.Now;
            
            Log($"Became candidate for term {_currentTerm}");
            StartElection();
        }

        private void StartElection()
        {
            Log($"Starting election for term {_currentTerm}");
            
            int votesReceived = 1; // Vote for self
            int votesNeeded = (_peers.Count + 1) / 2 + 1;
            
            var lastLogIndex = _log.Count - 1;
            var lastLogTerm = _log[lastLogIndex].Term;
            
            var message = Message.RequestVote(_currentTerm, _id, lastLogIndex, lastLogTerm);
            BroadcastMessage(message);
        }

        private void BecomeLeader()
        {
            _state = NodeState.Leader;
            _leaderId = _id;
            
            _nextIndex.Clear();
            _matchIndex.Clear();
            
            foreach (var peer in _peers)
            {
                _nextIndex[peer.Id] = _log.Count;
                _matchIndex[peer.Id] = 0;
            }
            
            Log($"*** BECAME LEADER for term {_currentTerm} ***");
            SendHeartbeats();
        }

        private void BecomeFollower(int term)
        {
            _state = NodeState.Follower;
            _currentTerm = term;
            _votedFor = null;
            _lastHeartbeat = DateTime.Now;
            
            Log($"Became follower for term {_currentTerm}");
        }

        private void SendHeartbeats()
        {
            foreach (var peer in _peers)
            {
                int nextIndex = _nextIndex[peer.Id];
                int prevLogIndex = nextIndex - 1;
                int prevLogTerm = prevLogIndex >= 0 ? _log[prevLogIndex].Term : 0;
                
                var entries = _log.Skip(nextIndex).ToList();
                var message = Message.AppendEntries(_currentTerm, _id, prevLogIndex, prevLogTerm, 
                    entries, _commitIndex);
                
                SendMessage(message, peer);
            }
        }

        private async Task HandleMessage(Message message)
        {
            lock (_lock)
            {
                // Update term if we see a higher one
                if (message.Term > _currentTerm)
                {
                    BecomeFollower(message.Term);
                }
                
                switch (message.Type)
                {
                    case MessageType.RequestVote:
                        HandleRequestVote(message);
                        break;
                    
                    case MessageType.RequestVoteResponse:
                        HandleRequestVoteResponse(message);
                        break;
                    
                    case MessageType.AppendEntries:
                        HandleAppendEntries(message);
                        break;
                    
                    case MessageType.AppendEntriesResponse:
                        HandleAppendEntriesResponse(message);
                        break;
                }
            }
        }

        private void HandleRequestVote(Message message)
        {
            int candidateId = message.SenderId;
            int lastLogIndex = Convert.ToInt32(message.Data["lastLogIndex"]);
            int lastLogTerm = Convert.ToInt32(message.Data["lastLogTerm"]);
            
            bool voteGranted = false;
            
            if (message.Term >= _currentTerm)
            {
                bool logUpToDate = lastLogTerm > _log[^1].Term ||
                    (lastLogTerm == _log[^1].Term && lastLogIndex >= _log.Count - 1);
                
                if ((_votedFor == null || _votedFor == candidateId) && logUpToDate)
                {
                    _votedFor = candidateId;
                    voteGranted = true;
                    _lastHeartbeat = DateTime.Now;
                    Log($"Voted for node {candidateId} in term {message.Term}");
                }
            }
            
            var response = Message.RequestVoteResponse(_currentTerm, _id, voteGranted);
            SendMessage(response, _peers.First(p => p.Id == candidateId));
        }

        private void HandleRequestVoteResponse(Message message)
        {
            if (_state != NodeState.Candidate || message.Term != _currentTerm)
                return;
            
            bool voteGranted = Convert.ToBoolean(message.Data["voteGranted"]);
            
            if (voteGranted)
            {
                int votesReceived = 1 + _peers.Count(p => true); // Simplified vote counting
                int votesNeeded = (_peers.Count + 1) / 2 + 1;
                
                if (votesReceived >= votesNeeded)
                {
                    BecomeLeader();
                }
            }
        }

        private void HandleAppendEntries(Message message)
        {
            _lastHeartbeat = DateTime.Now;
            _leaderId = message.SenderId;
            
            if (message.Term >= _currentTerm)
            {
                if (_state != NodeState.Follower)
                {
                    BecomeFollower(message.Term);
                }
                
                int prevLogIndex = Convert.ToInt32(message.Data["prevLogIndex"]);
                int prevLogTerm = Convert.ToInt32(message.Data["prevLogTerm"]);
                
                bool success = true;
                int matchIndex = _log.Count - 1;
                
                // Verify log consistency
                if (prevLogIndex > 0 && (prevLogIndex >= _log.Count || _log[prevLogIndex].Term != prevLogTerm))
                {
                    success = false;
                }
                else
                {
                    // Append entries (simplified - just adds new entries)
                    var entries = JsonSerializer.Deserialize<List<LogEntry>>(
                        JsonSerializer.Serialize(message.Data["entries"]));
                    
                    if (entries != null && entries.Count > 0)
                    {
                        foreach (var entry in entries)
                        {
                            if (entry.Index >= _log.Count)
                            {
                                _log.Add(entry);
                                Log($"Appended entry: {entry}");
                            }
                        }
                        matchIndex = _log.Count - 1;
                    }
                    
                    // Update commit index
                    int leaderCommit = Convert.ToInt32(message.Data["leaderCommit"]);
                    if (leaderCommit > _commitIndex)
                    {
                        _commitIndex = Math.Min(leaderCommit, _log.Count - 1);
                        ApplyCommittedEntries();
                    }
                }
                
                var response = Message.AppendEntriesResponse(_currentTerm, _id, success, matchIndex);
                SendMessage(response, _peers.First(p => p.Id == message.SenderId));
            }
        }

        private void HandleAppendEntriesResponse(Message message)
        {
            if (_state != NodeState.Leader || message.Term != _currentTerm)
                return;
            
            int followerId = message.SenderId;
            bool success = Convert.ToBoolean(message.Data["success"]);
            int matchIndex = Convert.ToInt32(message.Data["matchIndex"]);
            
            if (success)
            {
                _nextIndex[followerId] = matchIndex + 1;
                _matchIndex[followerId] = matchIndex;
                
                // Try to advance commit index
                for (int i = _commitIndex + 1; i < _log.Count; i++)
                {
                    if (_log[i].Term == _currentTerm)
                    {
                        int replicationCount = 1 + _matchIndex.Values.Count(m => m >= i);
                        if (replicationCount > (_peers.Count + 1) / 2)
                        {
                            _commitIndex = i;
                            Log($"Committed entry at index {i}");
                            ApplyCommittedEntries();
                        }
                    }
                }
            }
            else
            {
                _nextIndex[followerId] = Math.Max(1, _nextIndex[followerId] - 1);
            }
        }

        private void ApplyCommittedEntries()
        {
            while (_lastApplied < _commitIndex)
            {
                _lastApplied++;
                var entry = _log[_lastApplied];
                Log($"Applied: {entry}");
            }
        }

        public bool AppendCommand(string command)
        {
            lock (_lock)
            {
                if (_state != NodeState.Leader)
                {
                    Log($"Cannot append - not leader (current leader: {_leaderId})");
                    return false;
                }
                
                var entry = new LogEntry(_currentTerm, _log.Count, command);
                _log.Add(entry);
                Log($"Leader appended: {entry}");
                
                SendHeartbeats();
                return true;
            }
        }

        private void SendMessage(Message message, NodeInfo peer)
        {
            try
            {
                string json = JsonSerializer.Serialize(message);
                byte[] data = Encoding.UTF8.GetBytes(json);
                _udpClient.Send(data, data.Length, peer.Host, peer.Port);
            }
            catch
            {
                // Network errors are expected
            }
        }

        private void BroadcastMessage(Message message)
        {
            foreach (var peer in _peers)
            {
                SendMessage(message, peer);
            }
        }

        private void Log(string message)
        {
            Console.WriteLine($"[Node {_id}] [{_state}] {message}");
        }

        public void PrintStatus()
        {
            lock (_lock)
            {
                Console.WriteLine($"\n=== Node {_id} Status ===");
                Console.WriteLine($"State: {_state}");
                Console.WriteLine($"Term: {_currentTerm}");
                Console.WriteLine($"Leader: {(_leaderId >= 0 ? _leaderId.ToString() : "None")}");
                Console.WriteLine($"Log entries: {_log.Count}");
                Console.WriteLine($"Commit index: {_commitIndex}");
                Console.WriteLine($"Last applied: {_lastApplied}");
                
                if (_log.Count > 1)
                {
                    Console.WriteLine("\nCommitted Log:");
                    for (int i = 1; i <= _commitIndex; i++)
                    {
                        Console.WriteLine($"  {_log[i]}");
                    }
                }
            }
        }
    }

    // ===== NODE INFO =====
    public class NodeInfo
    {
        public int Id { get; set; }
        public string Host { get; set; }
        public int Port { get; set; }

        public NodeInfo(int id, string host, int port)
        {
            Id = id;
            Host = host;
            Port = port;
        }
    }

    // ===== CLUSTER MANAGER =====
    public class ClusterManager
    {
        private readonly List<RaftNode> _nodes = new();
        private readonly List<NodeInfo> _nodeInfos = new();

        public void CreateCluster(int nodeCount, int basePort = 9000)
        {
            Console.WriteLine($"Creating cluster with {nodeCount} nodes...");
            
            // Create node info for all nodes
            for (int i = 0; i < nodeCount; i++)
            {
                _nodeInfos.Add(new NodeInfo(i, "127.0.0.1", basePort + i));
            }
            
            // Create nodes with peer information
            for (int i = 0; i < nodeCount; i++)
            {
                var peers = _nodeInfos.Where(n => n.Id != i).ToList();
                var node = new RaftNode(i, basePort + i, peers);
                _nodes.Add(node);
            }
            
            // Start all nodes
            foreach (var node in _nodes)
            {
                node.Start();
            }
            
            Console.WriteLine("Cluster created and started!\n");
        }

        public void StopCluster()
        {
            foreach (var node in _nodes)
            {
                node.Stop();
            }
            _nodes.Clear();
            _nodeInfos.Clear();
        }

        public RaftNode GetNode(int id) => _nodes.FirstOrDefault(n => n.Id == id);

        public RaftNode GetLeader()
        {
            return _nodes.FirstOrDefault(n => n.State == NodeState.Leader);
        }

        public void PrintClusterStatus()
        {
            Console.WriteLine("\n========== CLUSTER STATUS ==========");
            foreach (var node in _nodes)
            {
                Console.WriteLine($"Node {node.Id}: {node.State,-10} Term: {node.CurrentTerm}  " +
                    $"Log: {node.LogCount}  Commit: {node.CommitIndex}");
            }
            Console.WriteLine("====================================\n");
        }
    }

    // ===== MAIN PROGRAM =====
    class Program
    {
        static async Task Main(string[] args)
        {
            Console.WriteLine("=== Raft Distributed Consensus System ===\n");
            
            var cluster = new ClusterManager();
            cluster.CreateCluster(5);
            
            Console.WriteLine("Waiting for leader election...");
            await Task.Delay(2000);
            
            cluster.PrintClusterStatus();
            
            // Demo: Append commands through leader
            Console.WriteLine("\n=== Appending Commands ===");
            await Task.Delay(1000);
            
            for (int i = 1; i <= 5; i++)
            {
                var leader = cluster.GetLeader();
                if (leader != null)
                {
                    leader.AppendCommand($"SET key{i} = value{i}");
                    await Task.Delay(500);
                }
            }
            
            await Task.Delay(2000);
            cluster.PrintClusterStatus();
            
            // Show detailed status of each node
            Console.WriteLine("\n=== Detailed Node Status ===");
            foreach (var node in new[] { 0, 1, 2 })
            {
                cluster.GetNode(node)?.PrintStatus();
            }
            
            Console.WriteLine("\n\nPress Enter to simulate leader failure...");
            Console.ReadLine();
            
            // Simulate leader failure
            var currentLeader = cluster.GetLeader();
            if (currentLeader != null)
            {
                Console.WriteLine($"\nStopping leader (Node {currentLeader.Id})...");
                currentLeader.Stop();
                
                Console.WriteLine("Waiting for new leader election...");
                await Task.Delay(3000);
                
                cluster.PrintClusterStatus();
            }
            
            Console.WriteLine("\nPress Enter to shutdown cluster...");
            Console.ReadLine();
            
            cluster.StopCluster();
            Console.WriteLine("\nCluster stopped. Goodbye!");
        }
    }
}
