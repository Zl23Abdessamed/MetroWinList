using System;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Threading.Tasks;
using Windows.Foundation;
using Windows.Storage.Streams;
using Windows.Web.Http;

namespace MetroWinList.Helpers
{
    /// <summary>
    /// Downloads audio content to memory buffer for reliable playback
    /// </summary>
    public static class AudioStreamHelper
    {
        /// <summary>
        /// Downloads audio from URL and returns an InMemoryRandomAccessStream
        /// </summary>
        public static async Task<InMemoryRandomAccessStream?> DownloadToMemoryStreamAsync(
            HttpClient client, 
            Uri uri, 
            IProgress<double>? progress = null)
        {
            try
            {
                System.Diagnostics.Debug.WriteLine($"[AudioStreamHelper] Starting download from: {uri.Host}");

                var request = new HttpRequestMessage(HttpMethod.Get, uri);
                
                var response = await client.SendRequestAsync(request, HttpCompletionOption.ResponseHeadersRead);
                response.EnsureSuccessStatusCode();

                var contentLength = response.Content.Headers.ContentLength ?? 0UL;
                System.Diagnostics.Debug.WriteLine($"[AudioStreamHelper] Content length: {contentLength} bytes");

                var memoryStream = new InMemoryRandomAccessStream();
                var buffer = await response.Content.ReadAsBufferAsync();
                
                await memoryStream.WriteAsync(buffer);
                memoryStream.Seek(0);

                System.Diagnostics.Debug.WriteLine($"[AudioStreamHelper] Download complete: {buffer.Length} bytes");
                
                return memoryStream;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[AudioStreamHelper] Download error: {ex.Message}");
                return null;
            }
        }

        /// <summary>
        /// Downloads audio with progress reporting
        /// </summary>
        public static async Task<InMemoryRandomAccessStream?> DownloadToMemoryStreamWithProgressAsync(
            HttpClient client,
            Uri uri,
            IProgress<double>? progress = null)
        {
            try
            {
                System.Diagnostics.Debug.WriteLine($"[AudioStreamHelper] Starting chunked download from: {uri.Host}");

                var request = new HttpRequestMessage(HttpMethod.Get, uri);

                var response = await client.SendRequestAsync(request, HttpCompletionOption.ResponseHeadersRead);
                response.EnsureSuccessStatusCode();

                var contentLength = response.Content.Headers.ContentLength ?? 0UL;
                System.Diagnostics.Debug.WriteLine($"[AudioStreamHelper] Content length: {contentLength} bytes");

                var memoryStream = new InMemoryRandomAccessStream();
                var inputStream = await response.Content.ReadAsInputStreamAsync();
                
                const uint bufferSize = 65536; // 64KB chunks
                var buffer = new Windows.Storage.Streams.Buffer(bufferSize);
                ulong totalBytesRead = 0;

                IBuffer readBuffer;
                do
                {
                    readBuffer = await inputStream.ReadAsync(buffer, bufferSize, InputStreamOptions.Partial);
                    if (readBuffer.Length > 0)
                    {
                        await memoryStream.WriteAsync(readBuffer);
                        totalBytesRead += readBuffer.Length;

                        if (contentLength > 0)
                        {
                            var progressPercent = (double)totalBytesRead / contentLength * 100;
                            progress?.Report(progressPercent);
                        }
                    }
                } while (readBuffer.Length > 0);

                memoryStream.Seek(0);

                System.Diagnostics.Debug.WriteLine($"[AudioStreamHelper] Download complete: {totalBytesRead} bytes");

                return memoryStream;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[AudioStreamHelper] Chunked download error: {ex.Message}");
                return null;
            }
        }
    }
}
