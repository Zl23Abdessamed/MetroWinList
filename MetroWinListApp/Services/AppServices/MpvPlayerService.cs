using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.UI.Dispatching;

namespace MetroWinList.Services.AppServices
{
    /// <summary>
    /// Service to control mpv.exe for audio playback via JSON IPC
    /// </summary>
    public class MpvPlayerService : IDisposable
    {
        private Process? _mpvProcess;
        private NamedPipeClientStream? _pipeClient;
        private StreamWriter? _pipeWriter;
        private StreamReader? _pipeReader;
        private readonly string _mpvPath;
        private readonly string _pipeName;
        private readonly DispatcherQueue _dispatcherQueue;
        private CancellationTokenSource? _listenerCts;
        private Task? _listenerTask;
        private int _requestId = 0;
        private bool _isDisposed;

        // Playback state
        public bool IsPlaying { get; private set; }
        public bool IsPaused { get; private set; }
        public double Position { get; private set; }
        public double Duration { get; private set; }
        public double Volume { get; private set; } = 100;
        public bool IsMuted { get; private set; }

        // Events
        public event EventHandler<bool>? PlaybackStateChanged;
        public event EventHandler<double>? PositionChanged;
        public event EventHandler<double>? DurationChanged;
        public event EventHandler? MediaEnded;
        public event EventHandler<string>? ErrorOccurred;
        public event EventHandler? MediaLoaded;

        private readonly string _ytdlpPath;
        private readonly string _mpvDir;

        public MpvPlayerService(DispatcherQueue dispatcherQueue)
        {
            _dispatcherQueue = dispatcherQueue;
            _pipeName = $"mpv_pipe_{Guid.NewGuid():N}";
            
            // Find mpv.exe path
            var baseDir = AppDomain.CurrentDomain.BaseDirectory;
            _mpvDir = Path.Combine(baseDir, "Scripts", "mpv");
            _mpvPath = Path.Combine(_mpvDir, "mpv.exe");
            
            // Find yt-dlp - check multiple locations in priority order
            _ytdlpPath = FindYtDlpPath(baseDir);
            
            Debug.WriteLine($"[MpvPlayerService] MPV path: {_mpvPath}");
            Debug.WriteLine($"[MpvPlayerService] yt-dlp path: {_ytdlpPath}");
            Debug.WriteLine($"[MpvPlayerService] Pipe name: {_pipeName}");
        }

        private string FindYtDlpPath(string baseDir)
        {
            // Priority 1: yt-dlp in mpv folder (recommended location)
            var mpvFolderPath = Path.Combine(baseDir, "Scripts", "mpv", "yt-dlp.exe");
            if (File.Exists(mpvFolderPath))
            {
                Debug.WriteLine($"[MpvPlayerService] Found yt-dlp in mpv folder");
                return mpvFolderPath;
            }
            
            // Priority 2: Python venv in output directory
            var venvPath = Path.Combine(baseDir, "Scripts", "python", "venv", "Scripts", "yt-dlp.exe");
            if (File.Exists(venvPath))
            {
                Debug.WriteLine($"[MpvPlayerService] Found yt-dlp in venv");
                return venvPath;
            }
            
            // Priority 3: Check source directory (for development)
            var sourceDir = Path.GetFullPath(Path.Combine(baseDir, "..", "..", "..", "..", "..", ".."));
            var sourceVenvPath = Path.Combine(sourceDir, "Scripts", "python", "venv", "Scripts", "yt-dlp.exe");
            if (File.Exists(sourceVenvPath))
            {
                Debug.WriteLine($"[MpvPlayerService] Found yt-dlp in source venv");
                return sourceVenvPath;
            }
            
            // Priority 4: Check alongside mpv in source
            var sourceMpvPath = Path.Combine(sourceDir, "Scripts", "mpv", "yt-dlp.exe");
            if (File.Exists(sourceMpvPath))
            {
                Debug.WriteLine($"[MpvPlayerService] Found yt-dlp in source mpv folder");
                return sourceMpvPath;
            }
            
            Debug.WriteLine($"[MpvPlayerService] WARNING: yt-dlp.exe not found in any location!");
            Debug.WriteLine($"[MpvPlayerService] Please download yt-dlp.exe from https://github.com/yt-dlp/yt-dlp/releases");
            Debug.WriteLine($"[MpvPlayerService] and place it in: {Path.Combine(baseDir, "Scripts", "mpv")}");
            
            return mpvFolderPath; // Return expected path even if not found
        }

        public async Task<bool> InitializeAsync()
        {
            try
            {
                if (!File.Exists(_mpvPath))
                {
                    Debug.WriteLine($"[MpvPlayerService] ERROR: mpv.exe not found at {_mpvPath}");
                    ErrorOccurred?.Invoke(this, $"mpv.exe not found at {_mpvPath}");
                    return false;
                }

                Debug.WriteLine($"[MpvPlayerService] MPV found at {_mpvPath}, ready to play");
                return true;
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[MpvPlayerService] Initialize error: {ex.Message}");
                ErrorOccurred?.Invoke(this, ex.Message);
                return false;
            }
        }

        private async Task StartMpvProcessAsync()
        {
            // This method is kept for compatibility but we now start mpv with URL directly
            await Task.CompletedTask;
        }

        private async Task ConnectToPipeAsync()
        {
            await ConnectToPipeAsync(_pipeName);
        }

        private void StartEventListener()
        {
            _listenerCts?.Cancel();
            _listenerCts = new CancellationTokenSource();
            
            _listenerTask = Task.Run(async () =>
            {
                try
                {
                    while (!_listenerCts.Token.IsCancellationRequested && _pipeReader != null)
                    {
                        var line = await _pipeReader.ReadLineAsync(_listenerCts.Token);
                        if (line != null)
                        {
                            ProcessMpvEvent(line);
                        }
                    }
                }
                catch (OperationCanceledException)
                {
                    // Expected when cancellation is requested
                }
                catch (Exception ex)
                {
                    Debug.WriteLine($"[MpvPlayerService] Event listener error: {ex.Message}");
                }
            }, _listenerCts.Token);
        }

        private void ProcessMpvEvent(string json)
        {
            try
            {
                using var doc = JsonDocument.Parse(json);
                var root = doc.RootElement;

                if (root.TryGetProperty("event", out var eventProp))
                {
                    var eventName = eventProp.GetString();
                    Debug.WriteLine($"[MpvPlayerService] Event: {eventName}");

                    switch (eventName)
                    {
                        case "end-file":
                            // Check the reason for end-file
                            string? reason = null;
                            string? errorMessage = null;
                            
                            if (root.TryGetProperty("reason", out var reasonProp))
                            {
                                reason = reasonProp.GetString();
                                Debug.WriteLine($"[MpvPlayerService] end-file reason: {reason}");
                            }
                            if (root.TryGetProperty("file_error", out var errorProp))
                            {
                                errorMessage = errorProp.GetString();
                                Debug.WriteLine($"[MpvPlayerService] end-file error: {errorMessage}");
                            }
                            
                            _dispatcherQueue.TryEnqueue(() =>
                            {
                                IsPlaying = false;
                                
                                // Only fire MediaEnded for normal EOF, not for errors
                                if (reason == "eof")
                                {
                                    MediaEnded?.Invoke(this, EventArgs.Empty);
                                }
                                else if (reason == "error" && errorMessage != null)
                                {
                                    ErrorOccurred?.Invoke(this, $"Playback error: {errorMessage}");
                                }
                                else if (reason != "stop" && reason != "quit")
                                {
                                    // Unknown reason, could be an error
                                    MediaEnded?.Invoke(this, EventArgs.Empty);
                                }
                            });
                            break;

                        case "file-loaded":
                            _dispatcherQueue.TryEnqueue(() =>
                            {
                                IsPlaying = true;
                                IsPaused = false;
                                MediaLoaded?.Invoke(this, EventArgs.Empty);
                                PlaybackStateChanged?.Invoke(this, true);
                            });
                            break;

                        case "pause":
                            _dispatcherQueue.TryEnqueue(() =>
                            {
                                IsPaused = true;
                                PlaybackStateChanged?.Invoke(this, false);
                            });
                            break;

                        case "unpause":
                            _dispatcherQueue.TryEnqueue(() =>
                            {
                                IsPaused = false;
                                PlaybackStateChanged?.Invoke(this, true);
                            });
                            break;

                        case "property-change":
                            if (root.TryGetProperty("name", out var nameProp) && 
                                root.TryGetProperty("data", out var dataProp))
                            {
                                HandlePropertyChange(nameProp.GetString(), dataProp);
                            }
                            break;
                    }
                }
                
                // Log any errors in responses
                if (root.TryGetProperty("error", out var errProp))
                {
                    var err = errProp.GetString();
                    if (err != "success")
                    {
                        Debug.WriteLine($"[MpvPlayerService] Command error: {err}");
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[MpvPlayerService] ProcessMpvEvent error: {ex.Message}");
            }
        }

        private void HandlePropertyChange(string? propertyName, JsonElement data)
        {
            if (propertyName == null) return;

            // Extract values BEFORE dispatching (JsonDocument will be disposed after this method returns)
            switch (propertyName)
            {
                case "time-pos":
                    if (data.ValueKind == JsonValueKind.Number)
                    {
                        var pos = data.GetDouble();
                        _dispatcherQueue.TryEnqueue(() =>
                        {
                            Position = pos;
                            PositionChanged?.Invoke(this, Position);
                        });
                    }
                    break;

                case "duration":
                    if (data.ValueKind == JsonValueKind.Number)
                    {
                        var dur = data.GetDouble();
                        _dispatcherQueue.TryEnqueue(() =>
                        {
                            Duration = dur;
                            DurationChanged?.Invoke(this, Duration);
                        });
                    }
                    break;

                case "pause":
                    if (data.ValueKind == JsonValueKind.True || data.ValueKind == JsonValueKind.False)
                    {
                        var paused = data.GetBoolean();
                        _dispatcherQueue.TryEnqueue(() =>
                        {
                            IsPaused = paused;
                            PlaybackStateChanged?.Invoke(this, !IsPaused);
                        });
                    }
                    break;

                case "volume":
                    if (data.ValueKind == JsonValueKind.Number)
                    {
                        var vol = data.GetDouble();
                        _dispatcherQueue.TryEnqueue(() =>
                        {
                            Volume = vol;
                        });
                    }
                    break;

                case "mute":
                    if (data.ValueKind == JsonValueKind.True || data.ValueKind == JsonValueKind.False)
                    {
                        var muted = data.GetBoolean();
                        _dispatcherQueue.TryEnqueue(() =>
                        {
                            IsMuted = muted;
                        });
                    }
                    break;
            }
        }

        private async Task ObservePropertiesAsync()
        {
            // Observe time position for progress updates
            await SendCommandAsync("observe_property", 1, "time-pos");
            await SendCommandAsync("observe_property", 2, "duration");
            await SendCommandAsync("observe_property", 3, "pause");
            await SendCommandAsync("observe_property", 4, "volume");
            await SendCommandAsync("observe_property", 5, "mute");
        }

        private async Task<JsonElement?> SendCommandAsync(params object[] args)
        {
            if (_pipeWriter == null || _pipeClient == null || !_pipeClient.IsConnected)
            {
                Debug.WriteLine("[MpvPlayerService] Cannot send command - not connected");
                return null;
            }

            try
            {
                var requestId = Interlocked.Increment(ref _requestId);
                var command = new { command = args, request_id = requestId };
                var json = JsonSerializer.Serialize(command);

                Debug.WriteLine($"[MpvPlayerService] Sending: {json}");
                await _pipeWriter.WriteLineAsync(json);

                return null; // For simplicity, we rely on events for responses
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[MpvPlayerService] SendCommand error: {ex.Message}");
                return null;
            }
        }

        public async Task PlayUrlAsync(string url)
        {
            Debug.WriteLine($"[MpvPlayerService] Playing URL: {url.Substring(0, Math.Min(80, url.Length))}...");
            
            // Kill existing mpv process - we'll start a new one with the URL
            await StopAndDisposeCurrentProcessAsync();
            
            // Start mpv with the URL directly as command-line argument
            await StartMpvWithUrlAsync(url);
        }

        /// <summary>
        /// Play a URL with custom HTTP headers (for YouTube stream URLs)
        /// </summary>
        public async Task PlayUrlWithHeadersAsync(string url, Dictionary<string, string> headers)
        {
            Debug.WriteLine($"[MpvPlayerService] Playing URL with headers: {url.Substring(0, Math.Min(80, url.Length))}...");
            
            // Kill existing mpv process - we'll start a new one with the URL
            await StopAndDisposeCurrentProcessAsync();
            
            // Start mpv with the URL and headers
            await StartMpvWithUrlAsync(url, headers);
        }

        /// <summary>
        /// Play a YouTube video by its video ID using MPV's built-in yt-dlp support.
        /// This is more reliable than passing pre-extracted stream URLs.
        /// </summary>
        public async Task PlayYouTubeVideoAsync(string videoId)
        {
            // Use regular YouTube URL instead of YouTube Music - more compatible with yt-dlp
            var youtubeUrl = $"https://www.youtube.com/watch?v={videoId}";
            Debug.WriteLine($"[MpvPlayerService] Playing YouTube video: {videoId}");
            Debug.WriteLine($"[MpvPlayerService] YouTube URL: {youtubeUrl}");
            
            // Kill existing mpv process - we'll start a new one with the URL
            await StopAndDisposeCurrentProcessAsync();
            
            // Start mpv with the YouTube URL - MPV will use yt-dlp internally
            await StartMpvWithUrlAsync(youtubeUrl);
        }

        private async Task StopAndDisposeCurrentProcessAsync()
        {
            _listenerCts?.Cancel();
            
            try
            {
                _pipeWriter?.Dispose();
                _pipeReader?.Dispose();
                _pipeClient?.Dispose();
                _pipeWriter = null;
                _pipeReader = null;
                _pipeClient = null;

                if (_mpvProcess != null && !_mpvProcess.HasExited)
                {
                    _mpvProcess.Kill();
                    await _mpvProcess.WaitForExitAsync();
                    _mpvProcess.Dispose();
                    _mpvProcess = null;
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[MpvPlayerService] StopAndDispose error: {ex.Message}");
            }
            
            // Generate new pipe name for new process
            // Note: _pipeName is readonly, so we use a new field
        }

        private async Task StartMpvWithUrlAsync(string url, Dictionary<string, string>? headers = null)
        {
            try
            {
                // Create new pipe name for this instance
                var newPipeName = $"mpv_pipe_{Guid.NewGuid():N}";
                var pipeFullName = $@"\\.\pipe\{newPipeName}";

                // Start mpv with URL directly as argument
                // Use ArgumentList to properly handle URLs with special characters (& = ? etc.)
                var startInfo = new ProcessStartInfo
                {
                    FileName = _mpvPath,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    WindowStyle = ProcessWindowStyle.Hidden
                };

                // Using ArgumentList ensures proper escaping of URLs containing & and other special chars
                startInfo.ArgumentList.Add("--no-video");
                startInfo.ArgumentList.Add("--force-window=no");
                startInfo.ArgumentList.Add("--no-osc");
                startInfo.ArgumentList.Add($"--input-ipc-server={pipeFullName}");
                
                // If headers are provided, disable yt-dlp and use headers directly
                if (headers != null && headers.Count > 0)
                {
                    Debug.WriteLine("[MpvPlayerService] Using direct stream URL with HTTP headers");
                    startInfo.ArgumentList.Add("--ytdl=no"); // Disable yt-dlp for direct URLs
                    
                    // Add User-Agent header
                    if (headers.ContainsKey("User-Agent"))
                    {
                        startInfo.ArgumentList.Add($"--user-agent={headers["User-Agent"]}");
                    }
                    
                    // Add Referer if present
                    if (headers.ContainsKey("Referer"))
                    {
                        startInfo.ArgumentList.Add($"--referrer={headers["Referer"]}");
                    }
                    
                    // Build http-header-fields for other headers
                    var headerFields = new List<string>();
                    foreach (var header in headers)
                    {
                        if (header.Key != "User-Agent" && header.Key != "Referer")
                        {
                            headerFields.Add($"{header.Key}: {header.Value}");
                        }
                    }
                    
                    if (headerFields.Count > 0)
                    {
                        startInfo.ArgumentList.Add($"--http-header-fields={string.Join(",", headerFields)}");
                    }
                }
                else
                {
                    Debug.WriteLine("[MpvPlayerService] Using yt-dlp integration");
                    // Enable yt-dlp integration for YouTube URLs
                    startInfo.ArgumentList.Add("--ytdl=yes");
                    // Use simple format - let yt-dlp pick the best available audio
                    startInfo.ArgumentList.Add("--ytdl-format=bestaudio/best");
                    
                    // Pass yt-dlp options to avoid 403 errors
                    startInfo.ArgumentList.Add("--ytdl-raw-options=no-check-certificates=,geo-bypass=");
                    
                    // Point MPV to the yt-dlp executable in the Python venv
                    if (File.Exists(_ytdlpPath))
                    {
                        startInfo.ArgumentList.Add($"--script-opts=ytdl_hook-ytdl_path={_ytdlpPath}");
                        Debug.WriteLine($"[MpvPlayerService] Using yt-dlp at: {_ytdlpPath}");
                    }
                    else
                    {
                        Debug.WriteLine($"[MpvPlayerService] WARNING: yt-dlp not found at {_ytdlpPath}");
                    }
                }
                
                startInfo.ArgumentList.Add(url);

                Debug.WriteLine($"[MpvPlayerService] Starting MPV with URL as argument");
                Debug.WriteLine($"[MpvPlayerService] Pipe: {pipeFullName}");
                Debug.WriteLine($"[MpvPlayerService] URL: {url}");

                _mpvProcess = Process.Start(startInfo);

                if (_mpvProcess == null)
                {
                    Debug.WriteLine("[MpvPlayerService] ERROR: Failed to start mpv process");
                    ErrorOccurred?.Invoke(this, "Failed to start mpv process");
                    return;
                }

                // Read stderr/stdout for debugging
                _mpvProcess.ErrorDataReceived += (s, e) =>
                {
                    if (!string.IsNullOrEmpty(e.Data))
                        Debug.WriteLine($"[MPV STDERR] {e.Data}");
                };
                _mpvProcess.OutputDataReceived += (s, e) =>
                {
                    if (!string.IsNullOrEmpty(e.Data))
                        Debug.WriteLine($"[MPV STDOUT] {e.Data}");
                };
                _mpvProcess.BeginErrorReadLine();
                _mpvProcess.BeginOutputReadLine();

                Debug.WriteLine($"[MpvPlayerService] MPV started with PID: {_mpvProcess.Id}");

                // Wait for pipe to be available
                await Task.Delay(500);

                // Connect to the IPC pipe for control
                await ConnectToPipeAsync(newPipeName);

                // Start listening for events
                StartEventListener();

                // Observe properties for position/duration updates
                await ObservePropertiesAsync();

                // Mark as playing
                IsPlaying = true;
                IsPaused = false;
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[MpvPlayerService] StartMpvWithUrl error: {ex.Message}");
                ErrorOccurred?.Invoke(this, ex.Message);
            }
        }

        private async Task ConnectToPipeAsync(string pipeName)
        {
            try
            {
                _pipeClient?.Dispose();

                _pipeClient = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut, PipeOptions.Asynchronous);
                
                Debug.WriteLine($"[MpvPlayerService] Connecting to pipe: {pipeName}");
                await _pipeClient.ConnectAsync(5000);
                
                // Use UTF8 encoding WITHOUT BOM - BOM corrupts the first JSON command to MPV
                var utf8NoBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
                _pipeWriter = new StreamWriter(_pipeClient, utf8NoBom) { AutoFlush = true };
                _pipeReader = new StreamReader(_pipeClient, utf8NoBom);

                Debug.WriteLine($"[MpvPlayerService] Connected to MPV IPC pipe");
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[MpvPlayerService] ConnectToPipe error: {ex.Message}");
                // Don't throw - mpv might still play without IPC control
            }
        }

        public async Task PlayAsync()
        {
            await SendCommandAsync("set_property", "pause", false);
        }

        public async Task PauseAsync()
        {
            await SendCommandAsync("set_property", "pause", true);
        }

        public async Task TogglePlayPauseAsync()
        {
            await SendCommandAsync("cycle", "pause");
        }

        public async Task StopAsync()
        {
            await SendCommandAsync("stop");
            IsPlaying = false;
            IsPaused = false;
        }

        public async Task SeekAsync(double seconds)
        {
            await SendCommandAsync("seek", seconds, "absolute");
        }

        public async Task SeekRelativeAsync(double seconds)
        {
            await SendCommandAsync("seek", seconds, "relative");
        }

        public async Task SetVolumeAsync(double volume)
        {
            Volume = Math.Clamp(volume, 0, 100);
            await SendCommandAsync("set_property", "volume", Volume);
        }

        public async Task SetMuteAsync(bool mute)
        {
            IsMuted = mute;
            await SendCommandAsync("set_property", "mute", mute);
        }

        public async Task ToggleMuteAsync()
        {
            await SendCommandAsync("cycle", "mute");
        }

        public void Dispose()
        {
            if (_isDisposed) return;
            _isDisposed = true;

            Debug.WriteLine("[MpvPlayerService] Disposing - shutting down MPV...");

            // Cancel the listener task
            _listenerCts?.Cancel();

            try
            {
                // Try to send quit command to mpv gracefully first
                if (_mpvProcess != null && !_mpvProcess.HasExited && _pipeWriter != null)
                {
                    try
                    {
                        var quitCommand = new { command = new[] { "quit" } };
                        var json = JsonSerializer.Serialize(quitCommand);
                        _pipeWriter.WriteLine(json);
                        _pipeWriter.Flush();
                        
                        Debug.WriteLine("[MpvPlayerService] Sent quit command to MPV");
                        
                        // Wait a short time for graceful shutdown
                        if (!_mpvProcess.WaitForExit(1000))
                        {
                            Debug.WriteLine("[MpvPlayerService] MPV did not exit gracefully, forcing kill...");
                            _mpvProcess.Kill();
                        }
                        else
                        {
                            Debug.WriteLine("[MpvPlayerService] MPV exited gracefully");
                        }
                    }
                    catch (Exception ex)
                    {
                        Debug.WriteLine($"[MpvPlayerService] Error sending quit command: {ex.Message}");
                        // If quit command fails, force kill
                        if (!_mpvProcess.HasExited)
                        {
                            _mpvProcess.Kill();
                        }
                    }
                }

                // Cleanup resources
                _pipeWriter?.Dispose();
                _pipeReader?.Dispose();
                _pipeClient?.Dispose();
                _mpvProcess?.Dispose();

                Debug.WriteLine("[MpvPlayerService] Disposed successfully");
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[MpvPlayerService] Dispose error: {ex.Message}");
            }
        }
    }
}
