using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;

namespace MetroWinList.Services.AppServices
{
   
    public class PythonWorkerService : IDisposable
    {
        private Process? _pythonProcess;
        private StreamWriter? _pythonInput;
        private StreamReader? _pythonOutput;
        private StreamReader? _pythonError;
        private bool _isRunning;
        private readonly object _lock = new object();
        private int _requestIdCounter = 0;
        private readonly Dictionary<string, TaskCompletionSource<PythonResponse>> _pendingRequests;
        private readonly CancellationTokenSource _cancellationTokenSource;

        public event EventHandler<DownloadProgressEventArgs>? DownloadProgressChanged;
        public event EventHandler<string>? ErrorOccurred;
        public event EventHandler? WorkerReady;

        public bool IsReady { get; private set; }

        public PythonWorkerService()
        {
            _pendingRequests = new Dictionary<string, TaskCompletionSource<PythonResponse>>();
            _cancellationTokenSource = new CancellationTokenSource();
        }

        
        public async Task<bool> StartAsync()
        {
            if (_isRunning)
                return true;

            try
            {
                // Locate Python executable
                string? pythonPath = FindPythonExecutable();
                if (string.IsNullOrEmpty(pythonPath))
                {
                    ErrorOccurred?.Invoke(this, "Python executable not found. Please install Python 3.10 or higher.");
                    return false;
                }

                // Locate worker.py script
                string workerPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Scripts", "python", "worker.py");
                if (!File.Exists(workerPath))
                {
                    ErrorOccurred?.Invoke(this, $"Worker script not found at: {workerPath}");
                    return false;
                }

                // Configure process
                _pythonProcess = new Process
                {
                    StartInfo = new ProcessStartInfo
                    {
                        FileName = pythonPath,
                        Arguments = $"\"{workerPath}\"",
                        UseShellExecute = false,
                        RedirectStandardInput = true,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        CreateNoWindow = true,
                        StandardOutputEncoding = Encoding.UTF8,
                        StandardInputEncoding = new UTF8Encoding(false),
                        WorkingDirectory = Path.GetDirectoryName(workerPath)
                    }
                };

                // Start process
                _pythonProcess.Start();

                // Get streams
                _pythonInput = _pythonProcess.StandardInput;
                _pythonOutput = _pythonProcess.StandardOutput;
                _pythonError = _pythonProcess.StandardError;

                _isRunning = true;

                // Start listening for responses
                _ = Task.Run(() => ListenForResponsesAsync(_cancellationTokenSource.Token));
                _ = Task.Run(() => ListenForErrorsAsync(_cancellationTokenSource.Token));

                // Wait for ready signal
                await WaitForReadySignalAsync();

                return true;
            }
            catch (Exception ex)
            {
                ErrorOccurred?.Invoke(this, $"Failed to start Python worker: {ex.Message}");
                return false;
            }
        }

        public void Stop()
        {
            if (!_isRunning)
                return;

            try
            {
                _cancellationTokenSource.Cancel();
                _pythonInput?.Close();
                _pythonOutput?.Close();
                _pythonError?.Close();

                if (_pythonProcess != null && !_pythonProcess.HasExited)
                {
                    _pythonProcess.Kill();
                    _pythonProcess.WaitForExit(5000);
                }

                _isRunning = false;
                IsReady = false;
            }
            catch (Exception ex)
            {
                ErrorOccurred?.Invoke(this, $"Error stopping Python worker: {ex.Message}");
            }
        }

        public async Task<PythonResponse> SearchAsync(string query, string filter = "songs", int limit = 20)
        {
            Debug.WriteLine($"[PythonWorkerService.SearchAsync] Called with query: '{query}', filter: '{filter}', limit: {limit}");
            var request = new PythonRequest
            {
                Command = "search",
                Params = new Dictionary<string, object>
                {
                    { "query", query },
                    { "filter", filter },
                    { "limit", limit }
                }
            };
            var result = await SendRequestAsync(request);
            Debug.WriteLine($"[PythonWorkerService.SearchAsync] Completed. Success: {result.Success}, Error: {result.Error ?? "(none)"}");
            return result;
        }

        
        public async Task<PythonResponse> GetStreamUrlAsync(string videoId)
        {
            var request = new PythonRequest
            {
                Command = "get_stream_url",
                Params = new Dictionary<string, object>
                {
                    { "video_id", videoId }
                }
            };
            return await SendRequestAsync(request);
        }

        
        public async Task<PythonResponse> GetSongDetailsAsync(string videoId)
        {
            var request = new PythonRequest
            {
                Command = "get_song_details",
                Params = new Dictionary<string, object>
                {
                    { "video_id", videoId }
                }
            };
            return await SendRequestAsync(request);
        }

       
        public async Task<PythonResponse> GetAlbumDetailsAsync(string albumId)
        {
            var request = new PythonRequest
            {
                Command = "get_album_details",
                Params = new Dictionary<string, object>
                {
                    { "album_id", albumId }
                }
            };
            return await SendRequestAsync(request);
        }

        public async Task<PythonResponse> DownloadAsync(string videoId)
        {
            var request = new PythonRequest
            {
                Command = "download",
                Params = new Dictionary<string, object>
                {
                    { "video_id", videoId }
                }
            };
            return await SendRequestAsync(request);
        }

        
        public async Task<PythonResponse> SetDownloadDirectoryAsync(string directory)
        {
            var request = new PythonRequest
            {
                Command = "set_download_directory",
                Params = new Dictionary<string, object>
                {
                    { "directory", directory }
                }
            };
            return await SendRequestAsync(request);
        }

        public async Task<PythonResponse> PingAsync()
        {
            var request = new PythonRequest
            {
                Command = "ping"
            };
            return await SendRequestAsync(request);
        }

        /// <summary>
        /// Warm up the Python worker by sending a lightweight request.
        /// This prevents the first real user request from timing out.
        /// Call this after StartAsync() completes.
        /// </summary>
        public async Task WarmUpAsync()
        {
            try
            {
                Debug.WriteLine("[PythonWorkerService.WarmUpAsync] Starting warm-up request...");
                
                // Send a simple ping to wake up ytmusicapi and any cached connections
                var response = await PingAsync();
                
                if (response.Success)
                {
                    Debug.WriteLine("[PythonWorkerService.WarmUpAsync] Warm-up completed successfully");
                }
                else
                {
                    Debug.WriteLine($"[PythonWorkerService.WarmUpAsync] Warm-up failed: {response.Error}");
                }
            }
            catch (Exception ex)
            {
                // Don't throw - warm-up failure shouldn't prevent app from working
                Debug.WriteLine($"[PythonWorkerService.WarmUpAsync] Warm-up error: {ex.Message}");
            }
        }

        public async Task<PythonResponse> GetUrlInfoAsync(string url)
        {
            var request = new PythonRequest
            {
                Command = "get_url_info",
                Params = new Dictionary<string, object>
                {
                    { "url", url }
                }
            };
            return await SendRequestAsync(request);
        }

        public async Task<PythonResponse> DownloadPlaylistAsync(string url, int? startIndex = null, int? endIndex = null)
        {
            var parameters = new Dictionary<string, object>
            {
                { "url", url }
            };

            if (startIndex.HasValue)
                parameters["start_index"] = startIndex.Value;

            if (endIndex.HasValue)
                parameters["end_index"] = endIndex.Value;

            var request = new PythonRequest
            {
                Command = "download_playlist",
                Params = parameters
            };
            return await SendRequestAsync(request);
        }

        public async Task<PythonResponse> GetStreamUrlFromLinkAsync(string url)
        {
            var request = new PythonRequest
            {
                Command = "get_stream_url_from_link",
                Params = new Dictionary<string, object>
                {
                    { "url", url }
                }
            };
            return await SendRequestAsync(request);
        }

        
        private async Task<PythonResponse> SendRequestAsync(PythonRequest request)
        {
            Debug.WriteLine($"[PythonWorkerService.SendRequestAsync] Starting request. Command: '{request.Command}'");
            Debug.WriteLine($"[PythonWorkerService.SendRequestAsync] Worker state - IsRunning: {_isRunning}, IsReady: {IsReady}");
            
            if (!_isRunning || !IsReady)
            {
                Debug.WriteLine($"[PythonWorkerService.SendRequestAsync] ERROR: Python worker is not running or not ready!");
                throw new InvalidOperationException("Python worker is not running or not ready.");
            }

            // Generate request ID
            string requestId = GenerateRequestId();
            request.RequestId = requestId;
            Debug.WriteLine($"[PythonWorkerService.SendRequestAsync] Generated request ID: {requestId}");

            // Create task completion source
            var tcs = new TaskCompletionSource<PythonResponse>();
            lock (_lock)
            {
                _pendingRequests[requestId] = tcs;
                Debug.WriteLine($"[PythonWorkerService.SendRequestAsync] Added to pending requests. Total pending: {_pendingRequests.Count}");
            }

            try
            {
                // Serialize and send request
                string json = JsonSerializer.Serialize(request);
                Debug.WriteLine($"[PythonWorkerService.SendRequestAsync] Sending JSON to Python: {json}");
                await _pythonInput!.WriteLineAsync(json);
                await _pythonInput!.FlushAsync();
                Debug.WriteLine($"[PythonWorkerService.SendRequestAsync] Request sent successfully, waiting for response...");

                // Wait for response (with timeout)
                var timeoutTask = Task.Delay(TimeSpan.FromSeconds(30));
                var completedTask = await Task.WhenAny(tcs.Task, timeoutTask);
                if (completedTask == timeoutTask)
                {
                    Debug.WriteLine($"[PythonWorkerService.SendRequestAsync] TIMEOUT: Request {requestId} timed out after 30 seconds");
                    Debug.WriteLine($"[PythonWorkerService.SendRequestAsync] Command was: '{request.Command}'");
                    lock (_lock)
                    {
                        _pendingRequests.Remove(requestId);
                        Debug.WriteLine($"[PythonWorkerService.SendRequestAsync] Removed from pending requests. Remaining: {_pendingRequests.Count}");
                    }
                    throw new TimeoutException($"Request {requestId} timed out after 30 seconds.");
                }

                Debug.WriteLine($"[PythonWorkerService.SendRequestAsync] Response received for request {requestId}");
                return await tcs.Task;
            }
            catch (TimeoutException)
            {
                throw; // Re-throw timeout exceptions as-is
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[PythonWorkerService.SendRequestAsync] ERROR sending request: {ex.GetType().Name} - {ex.Message}");
                Debug.WriteLine($"[PythonWorkerService.SendRequestAsync] Stack trace: {ex.StackTrace}");
                lock (_lock)
                {
                    _pendingRequests.Remove(requestId);
                }
                throw new Exception($"Failed to send request: {ex.Message}", ex);
            }
        }

       
       
        private async Task ListenForResponsesAsync(CancellationToken cancellationToken)
        {
            Debug.WriteLine($"[PythonWorkerService.ListenForResponsesAsync] Response listener started");
            try
            {
                while (!cancellationToken.IsCancellationRequested && _isRunning)
                {
                    string? line = await _pythonOutput!.ReadLineAsync();
                    if (string.IsNullOrWhiteSpace(line))
                        continue;

                    Debug.WriteLine($"[PythonWorkerService.ListenForResponsesAsync] Received response line: {line}");

                    try
                    {
                        var jsonDocument = JsonDocument.Parse(line);
                        var root = jsonDocument.RootElement;

                        // Check if this is a ready signal
                        if (root.TryGetProperty("status", out var status) && status.GetString() == "ready")
                        {
                            Debug.WriteLine($"[PythonWorkerService.ListenForResponsesAsync] Received READY signal from Python worker");
                            IsReady = true;
                            WorkerReady?.Invoke(this, EventArgs.Empty);
                            continue;
                        }

                        // Check if this is a progress update
                        if (root.TryGetProperty("type", out var typeEl))
                        {
                            string? typeValue = typeEl.ValueKind == JsonValueKind.String ? typeEl.GetString() : null;
                            if (typeValue == "progress" || typeValue == "finished")
                            {
                                Debug.WriteLine($"[PythonWorkerService.ListenForResponsesAsync] Handling progress update: {typeValue}");
                                HandleProgressUpdate(root);
                                continue;
                            }
                        }

                        // Regular response with request_id
                        if (root.TryGetProperty("request_id", out var requestIdElement) &&
                            requestIdElement.ValueKind == JsonValueKind.String)
                        {
                            string requestId = requestIdElement.GetString()!;
                            Debug.WriteLine($"[PythonWorkerService.ListenForResponsesAsync] Processing response for request ID: {requestId}");

                            var response = new PythonResponse
                            {
                                RequestId = requestId,
                                Success = root.TryGetProperty("success", out var success) && success.GetBoolean(),
                                Error = root.TryGetProperty("error", out var errorEl) && errorEl.ValueKind == JsonValueKind.String
                                    ? errorEl.GetString() : null,
                                Data = root.TryGetProperty("data", out var data) ? data : null
                            };

                            Debug.WriteLine($"[PythonWorkerService.ListenForResponsesAsync] Response - Success: {response.Success}, Error: {(response.Error ?? "(none)")}");

                            lock (_lock)
                            {
                                if (_pendingRequests.TryGetValue(requestId, out var tcs))
                                {
                                    _pendingRequests.Remove(requestId);
                                    Debug.WriteLine($"[PythonWorkerService.ListenForResponsesAsync] Completing pending request {requestId}. Remaining pending: {_pendingRequests.Count}");
                                    tcs.SetResult(response);
                                }
                                else
                                {
                                    Debug.WriteLine($"[PythonWorkerService.ListenForResponsesAsync] WARNING: No pending request found for request ID {requestId}");
                                }
                            }
                        }
                        else
                        {
                            Debug.WriteLine($"[PythonWorkerService.ListenForResponsesAsync] WARNING: Response missing request_id property");
                        }
                    }
                    catch (JsonException ex)
                    {
                        Debug.WriteLine($"[PythonWorkerService.ListenForResponsesAsync] JSON PARSE ERROR: {ex.Message}");
                        Debug.WriteLine($"[PythonWorkerService.ListenForResponsesAsync] Failed line was: {line}");
                        ErrorOccurred?.Invoke(this, $"Failed to parse JSON response: {ex.Message}");
                    }
                }
                Debug.WriteLine($"[PythonWorkerService.ListenForResponsesAsync] Response listener stopped (cancellation requested or worker stopped)");
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[PythonWorkerService.ListenForResponsesAsync] CRITICAL ERROR: {ex.GetType().Name} - {ex.Message}");
                Debug.WriteLine($"[PythonWorkerService.ListenForResponsesAsync] Stack trace: {ex.StackTrace}");
                ErrorOccurred?.Invoke(this, $"Error in response listener: {ex.Message}");
            }
        }

        
        private async Task ListenForErrorsAsync(CancellationToken cancellationToken)
        {
            Debug.WriteLine($"[PythonWorkerService.ListenForErrorsAsync] Error listener started");
            try
            {
                while (!cancellationToken.IsCancellationRequested && _isRunning)
                {
                    string? errorLine = await _pythonError!.ReadLineAsync();
                    if (!string.IsNullOrWhiteSpace(errorLine))
                    {
                        Debug.WriteLine($"[PythonWorkerService.ListenForErrorsAsync] PYTHON STDERR: {errorLine}");
                        ErrorOccurred?.Invoke(this, $"Python worker error: {errorLine}");
                    }
                }
                Debug.WriteLine($"[PythonWorkerService.ListenForErrorsAsync] Error listener stopped");
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[PythonWorkerService.ListenForErrorsAsync] ERROR: {ex.Message}");
                ErrorOccurred?.Invoke(this, $"Error in error listener: {ex.Message}");
            }
        }

        private async Task WaitForReadySignalAsync()
        {
            var timeout = Task.Delay(TimeSpan.FromSeconds(10));
            while (!IsReady)
            {
                if (await Task.WhenAny(Task.Delay(100), timeout) == timeout)
                {
                    throw new TimeoutException("Python worker did not send ready signal within 10 seconds.");
                }
            }
        }

        
        private void HandleProgressUpdate(JsonElement root)
        {
            try
            {
                string requestId = root.GetProperty("request_id").GetString()!;
                string typeValue = root.GetProperty("type").GetString()!;

                var args = new DownloadProgressEventArgs
                {
                    RequestId = requestId,
                    Type = typeValue
                };

                if (typeValue == "progress")
                {
                    args.DownloadedBytes = root.TryGetProperty("downloaded_bytes", out var db) && db.TryGetInt64(out var dbv) ? dbv : 0;
                    args.TotalBytes = root.TryGetProperty("total_bytes", out var tb) && tb.TryGetInt64(out var tbv) ? tbv : 0;
                    args.Speed = root.TryGetProperty("speed", out var sp) && sp.TryGetDouble(out var spv) ? spv : 0;
                    args.Eta = root.TryGetProperty("eta", out var etaEl) && etaEl.TryGetInt32(out var etav) ? etav : 0;

                    args.Percentage = "0%";
                    if (root.TryGetProperty("percentage", out var pct) && pct.ValueKind == JsonValueKind.String)
                    {
                        args.Percentage = pct.GetString() ?? "0%";
                    }
                }
                else if (typeValue == "finished")
                {
                    if (root.TryGetProperty("filename", out var fn) && fn.ValueKind == JsonValueKind.String)
                    {
                        args.Filename = fn.GetString();
                    }
                }

                DownloadProgressChanged?.Invoke(this, args);
            }
            catch (Exception ex)
            {
                ErrorOccurred?.Invoke(this, $"Error handling progress update: {ex.Message}");
            }
        }

      
        private string GenerateRequestId()
        {
            return $"req_{Interlocked.Increment(ref _requestIdCounter)}_{DateTime.UtcNow.Ticks}";
        }

        
        private string? FindPythonExecutable()
        {
            // Try common Python paths
            string[] pythonPaths = new[]
            {
                "python",
                "python3",
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "Programs", "Python", "Python310", "python.exe"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "Programs", "Python", "Python311", "python.exe"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "Programs", "Python", "Python312", "python.exe"),
                @"C:\Python310\python.exe",
                @"C:\Python311\python.exe",
                @"C:\Python312\python.exe"
            };

            foreach (var path in pythonPaths)
            {
                try
                {
                    var process = Process.Start(new ProcessStartInfo
                    {
                        FileName = path,
                        Arguments = "--version",
                        UseShellExecute = false,
                        RedirectStandardOutput = true,
                        CreateNoWindow = true
                    });

                    if (process != null)
                    {
                        process.WaitForExit(2000);
                        if (process.ExitCode == 0)
                        {
                            return path;
                        }
                    }
                }
                catch
                {
                    // Try next path
                    continue;
                }
            }

            return null;
        }

        public void Dispose()
        {
            Stop();
            _pythonProcess?.Dispose();
            _cancellationTokenSource?.Dispose();
        }
    }

    #region Helper Classes

    
    public class PythonRequest
    {
        [JsonPropertyName("command")]
        public string Command { get; set; } = null!;

        [JsonPropertyName("params")]
        public Dictionary<string, object>? Params { get; set; }

        [JsonPropertyName("request_id")]
        public string RequestId { get; set; } = null!;
    }

   
    public class PythonResponse
    {
        public string RequestId { get; set; } = null!;
        public bool Success { get; set; }
        public string? Error { get; set; }
        public JsonElement? Data { get; set; }

        public T? GetData<T>()
        {
            if (Data == null)
                return default;

            string rawText = Data.Value.GetRawText();
            return JsonSerializer.Deserialize<T>(rawText);
        }
    }

    
    public class DownloadProgressEventArgs : EventArgs
    {
        public string RequestId { get; set; } = null!;
        public string Type { get; set; } = null!;
        public long DownloadedBytes { get; set; }
        public long TotalBytes { get; set; }
        public double Speed { get; set; }
        public int Eta { get; set; }
        public string? Percentage { get; set; }
        public string? Filename { get; set; }

        public double ProgressPercentage
        {
            get
            {
                if (TotalBytes == 0) return 0;
                return (double)DownloadedBytes / TotalBytes * 100;
            }
        }
    }

    #endregion
}