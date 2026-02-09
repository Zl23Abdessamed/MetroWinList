#!/usr/bin/env python3
"""
MetroWinList Python Worker
Persistent background service for YouTube Music operations
Communication: JSON via stdin/stdout
"""

import sys
import io
import json
import os
from pathlib import Path
import yt_dlp
from ytmusicapi import YTMusic

# Configure UTF-8 encoding for stdin/stdout
sys.stdout = io.TextIOWrapper(sys.stdout.buffer, encoding='utf-8', line_buffering=True)
sys.stdin = io.TextIOWrapper(sys.stdin.buffer, encoding='utf-8', line_buffering=True)

class MetroWinListWorker:
    def __init__(self):
        """Initialize the worker with YTMusic and default yt-dlp options"""
        self.ytmusic = YTMusic()
        self.download_dir = str(Path.home() / "Music" / "MetroWinList")
        self.ensure_download_directory()
        
        # Default yt-dlp options with anti-403 measures
        self.ydl_opts = {
            'format': 'bestaudio/best',
            'outtmpl': os.path.join(self.download_dir, '%(title)s.%(ext)s'),
            'postprocessors': [{
                'key': 'FFmpegExtractAudio',
                'preferredcodec': 'mp3',
                'preferredquality': '192',
            }],
            'quiet': True,
            'no_warnings': True,
            'nocheckcertificate': True,
            'geo_bypass': True,
            'age_limit': None,
            'http_headers': {
                'User-Agent': 'Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36',
                'Accept': 'text/html,application/xhtml+xml,application/xml;q=0.9,*/*;q=0.8',
                'Accept-Language': 'en-us,en;q=0.5',
                'Sec-Fetch-Mode': 'navigate'
            },
            'extractor_args': {
                'youtube': {
                    'player_client': ['android', 'web'],
                    'player_skip': ['webpage', 'configs']
                }
            }
        }
    
    def ensure_download_directory(self):
        """Create downloads directory if it doesn't exist"""
        Path(self.download_dir).mkdir(parents=True, exist_ok=True)
    
    def send_response(self, response):
        """Send JSON response to C# via stdout"""
        try:
            json_str = json.dumps(response, ensure_ascii=False)
            print(json_str, flush=True)
        except UnicodeEncodeError as e:
            # Fallback: use ASCII-safe encoding
            error_response = {
                'success': False,
                'error': f'Unicode encoding error: {str(e)}'
            }
            print(json.dumps(error_response, ensure_ascii=True), flush=True)
        except Exception as e:
            error_response = {
                'success': False,
                'error': f'JSON serialization error: {str(e)}'
            }
            print(json.dumps(error_response, ensure_ascii=True), flush=True)
    
    def send_error(self, message, request_id=None):
        """Send error response"""
        response = {
            'success': False,
            'error': message
        }
        if request_id:
            response['request_id'] = request_id
        self.send_response(response)
    
    def handle_search(self, params, request_id):
        """Handle YouTube Music search"""
        try:
            query = params.get('query', '')
            filter_type = params.get('filter', 'songs')  # songs, albums, artists
            limit = params.get('limit', 20)
            
            results = self.ytmusic.search(query, filter=filter_type, limit=limit)
            
            response = {
                'success': True,
                'request_id': request_id,
                'data': results
            }
            self.send_response(response)
            
        except Exception as e:
            self.send_error(f'Search error: {str(e)}', request_id)
    
    def handle_get_stream_url(self, params, request_id):
        """Extract direct stream URL for a video"""
        try:
            video_id = params.get('video_id', '')
            
            if not video_id:
                self.send_error('video_id is required', request_id)
                return
            
            url = f'https://music.youtube.com/watch?v={video_id}'
            
            # Use permissive format - MPV can handle any audio format (opus, m4a, webm, etc.)
            # no_check_formats prevents 'Requested format is not available' errors
            ydl_opts = {
                'format': 'bestaudio/best',
                'quiet': True,
                'no_warnings': True,
                'nocheckcertificate': True,
                'geo_bypass': True,
                'no_check_formats': True,
                'http_headers': {
                    'User-Agent': 'Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36',
                    'Accept': 'text/html,application/xhtml+xml,application/xml;q=0.9,*/*;q=0.8',
                    'Accept-Language': 'en-us,en;q=0.5',
                    'Sec-Fetch-Mode': 'navigate'
                },
                'extractor_args': {
                    'youtube': {
                        'player_client': ['android', 'web'],
                        'player_skip': ['webpage', 'configs']
                    }
                }
            }
            
            with yt_dlp.YoutubeDL(ydl_opts) as ydl:
                info = ydl.extract_info(url, download=False)
                stream_url = info.get('url', '')
                
                # Get format information for debugging
                format_id = info.get('format_id', '')
                format_note = info.get('format_note', '')
                ext = info.get('ext', '')
                acodec = info.get('acodec', '')
                
                # Detect which player client produced the URL and use matching headers
                # Android client URLs contain '&c=ANDROID' and require Android User-Agent
                if stream_url and '&c=ANDROID' in stream_url:
                    http_headers = {
                        'User-Agent': 'com.google.android.youtube/19.09.37 (Linux; U; Android 11) gzip',
                    }
                else:
                    http_headers = info.get('http_headers', {})
                
                response = {
                    'success': True,
                    'request_id': request_id,
                    'data': {
                        'stream_url': stream_url,
                        'title': info.get('title', ''),
                        'duration': info.get('duration', 0),
                        'format_id': format_id,
                        'format_note': format_note,
                        'ext': ext,
                        'acodec': acodec,
                        'http_headers': http_headers
                    }
                }
                self.send_response(response)
                
        except Exception as e:
            self.send_error(f'Stream URL extraction error: {str(e)}', request_id)
    
    def handle_get_song_details(self, params, request_id):
        """Get detailed song information"""
        try:
            video_id = params.get('video_id', '')
            
            if not video_id:
                self.send_error('video_id is required', request_id)
                return
            
            song_info = self.ytmusic.get_song(video_id)
            
            response = {
                'success': True,
                'request_id': request_id,
                'data': song_info
            }
            self.send_response(response)
            
        except Exception as e:
            self.send_error(f'Song details error: {str(e)}', request_id)
    
    def handle_get_album_details(self, params, request_id):
        """Get album information"""
        try:
            album_id = params.get('album_id', '')
            
            if not album_id:
                self.send_error('album_id is required', request_id)
                return
            
            album_info = self.ytmusic.get_album(album_id)
            
            response = {
                'success': True,
                'request_id': request_id,
                'data': album_info
            }
            self.send_response(response)
            
        except Exception as e:
            self.send_error(f'Album details error: {str(e)}', request_id)
    
    def handle_download(self, params, request_id):
        """Download a song and report progress"""
        try:
            video_id = params.get('video_id', '')
            
            if not video_id:
                self.send_error('video_id is required', request_id)
                return
            
            url = f'https://music.youtube.com/watch?v={video_id}'
            
            # Progress hook
            def progress_hook(d):
                if d['status'] == 'downloading':
                    progress_data = {
                        'type': 'progress',
                        'request_id': request_id,
                        'downloaded_bytes': d.get('downloaded_bytes', 0),
                        'total_bytes': d.get('total_bytes', 0),
                        'speed': d.get('speed', 0),
                        'eta': d.get('eta', 0),
                        'percentage': d.get('_percent_str', '0%').strip()
                    }
                    self.send_response(progress_data)
                
                elif d['status'] == 'finished':
                    finish_data = {
                        'type': 'finished',
                        'request_id': request_id,
                        'filename': d.get('filename', '')
                    }
                    self.send_response(finish_data)
            
            # Update options with progress hook and enhanced anti-403 measures
            download_opts = self.ydl_opts.copy()
            download_opts['progress_hooks'] = [progress_hook]
            
            # Additional anti-403 settings for downloads
            download_opts.update({
                'nocheckcertificate': True,
                'geo_bypass': True,
                'age_limit': None,
                'http_headers': {
                    'User-Agent': 'Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36',
                    'Accept': 'text/html,application/xhtml+xml,application/xml;q=0.9,*/*;q=0.8',
                    'Accept-Language': 'en-us,en;q=0.5',
                    'Sec-Fetch-Mode': 'navigate',
                    'Accept-Encoding': 'gzip, deflate',
                    'Connection': 'keep-alive'
                },
                'extractor_args': {
                    'youtube': {
                        'player_client': ['android', 'web'],
                        'player_skip': ['webpage', 'configs']
                    }
                }
            })
            
            # Start download
            with yt_dlp.YoutubeDL(download_opts) as ydl:
                info = ydl.extract_info(url, download=True)
                
                # Get the actual downloaded filename
                if 'requested_downloads' in info and len(info['requested_downloads']) > 0:
                    filepath = info['requested_downloads'][0].get('filepath', '')
                else:
                    # Fallback: construct the path manually
                    title = info.get('title', 'unknown')
                    filepath = os.path.join(self.download_dir, f"{title}.mp3")
                
                # Send final success response
                response = {
                    'success': True,
                    'request_id': request_id,
                    'data': {
                        'title': info.get('title', ''),
                        'filepath': filepath
                    }
                }
                self.send_response(response)
                
        except Exception as e:
            self.send_error(f'Download error: {str(e)}', request_id)
    
    def handle_set_download_directory(self, params, request_id):
        """Update download directory"""
        try:
            new_dir = params.get('directory', '')
            
            if not new_dir:
                self.send_error('directory is required', request_id)
                return
            
            self.download_dir = new_dir
            self.ensure_download_directory()
            
            # Update ydl_opts
            self.ydl_opts['outtmpl'] = os.path.join(self.download_dir, '%(title)s.%(ext)s')
            
            response = {
                'success': True,
                'request_id': request_id,
                'data': {
                    'directory': self.download_dir
                }
            }
            self.send_response(response)
            
        except Exception as e:
            self.send_error(f'Directory update error: {str(e)}', request_id)

    def handle_get_url_info(self, params, request_id):
        """Get info for a YouTube URL (video or playlist)"""
        try:
            url = params.get('url', '')
            
            if not url:
                self.send_error('url is required', request_id)
                return
            
            # Extract info without downloading
            # no_check_formats prevents "Requested format is not available" errors
            info_opts = {
                'format': 'bestaudio/best',
                'quiet': True,
                'no_warnings': True,
                'extract_flat': 'in_playlist',
                'nocheckcertificate': True,
                'geo_bypass': True,
                'no_check_formats': True,
                'http_headers': {
                    'User-Agent': 'Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36',
                    'Accept': 'text/html,application/xhtml+xml,application/xml;q=0.9,*/*;q=0.8',
                    'Accept-Language': 'en-us,en;q=0.5',
                    'Sec-Fetch-Mode': 'navigate'
                },
                'extractor_args': {
                    'youtube': {
                        'player_client': ['android', 'web'],
                        'player_skip': ['webpage', 'configs']
                    }
                }
            }
            
            with yt_dlp.YoutubeDL(info_opts) as ydl:
                info = ydl.extract_info(url, download=False)
                
                # Check if it's a playlist or single video
                is_playlist = info.get('_type') == 'playlist'
                
                if is_playlist:
                    # Playlist info
                    entries = info.get('entries', [])
                    videos = []
                    
                    for entry in entries:
                        if entry:
                            videos.append({
                                'id': entry.get('id', ''),
                                'title': entry.get('title', ''),
                                'duration': entry.get('duration', 0),
                                'uploader': entry.get('uploader', ''),
                                'view_count': entry.get('view_count', 0)
                            })
                    
                    response_data = {
                        'type': 'playlist',
                        'title': info.get('title', ''),
                        'id': info.get('id', ''),
                        'uploader': info.get('uploader', ''),
                        'video_count': len(videos),
                        'videos': videos
                    }
                else:
                    # Single video info
                    response_data = {
                        'type': 'video',
                        'id': info.get('id', ''),
                        'title': info.get('title', ''),
                        'duration': info.get('duration', 0),
                        'uploader': info.get('uploader', ''),
                        'view_count': info.get('view_count', 0),
                        'description': info.get('description', ''),
                        'thumbnail': info.get('thumbnail', ''),
                        'formats': [
                            {
                                'format_id': f.get('format_id', ''),
                                'ext': f.get('ext', ''),
                                'quality': f.get('quality', ''),
                                'filesize': f.get('filesize', 0)
                            }
                            for f in info.get('formats', [])[:5]
                        ]
                    }
                
                response = {
                    'success': True,
                    'request_id': request_id,
                    'data': response_data
                }
                self.send_response(response)
                
        except Exception as e:
            self.send_error(f'URL info error: {str(e)}', request_id)

    def handle_download_playlist(self, params, request_id):
        """Download a YouTube playlist (full or range)"""
        try:
            url = params.get('url', '')
            start_index = params.get('start_index', 1)
            end_index = params.get('end_index', None)
            
            if not url:
                self.send_error('url is required', request_id)
                return
            
            # Progress hook for playlist
            def progress_hook(d):
                if d['status'] == 'downloading':
                    progress_data = {
                        'type': 'progress',
                        'request_id': request_id,
                        'filename': d.get('filename', ''),
                        'downloaded_bytes': d.get('downloaded_bytes', 0),
                        'total_bytes': d.get('total_bytes', 0),
                        'speed': d.get('speed', 0),
                        'eta': d.get('eta', 0),
                        'percentage': d.get('_percent_str', '0%').strip()
                    }
                    self.send_response(progress_data)
                
                elif d['status'] == 'finished':
                    finish_data = {
                        'type': 'finished',
                        'request_id': request_id,
                        'filename': d.get('filename', '')
                    }
                    self.send_response(finish_data)
            
            # Playlist download options
            playlist_opts = self.ydl_opts.copy()
            playlist_opts['progress_hooks'] = [progress_hook]
            playlist_opts['noprogress'] = True
            
            # Set playlist range if specified
            if end_index:
                playlist_opts['playlist_items'] = f'{start_index}-{end_index}'
            else:
                playlist_opts['playlist_items'] = f'{start_index}-'
            
            # Download the playlist
            with yt_dlp.YoutubeDL(playlist_opts) as ydl:
                info = ydl.extract_info(url, download=True)
                
                # Collect downloaded files
                downloaded_files = []
                if 'entries' in info:
                    for entry in info['entries']:
                        if entry:
                            title = entry.get('title', 'unknown')
                            filepath = os.path.join(self.download_dir, f"{title}.mp3")
                            downloaded_files.append({
                                'title': title,
                                'filepath': filepath,
                                'video_id': entry.get('id', '')
                            })
                
                # Send final success response
                response = {
                    'success': True,
                    'request_id': request_id,
                    'data': {
                        'playlist_title': info.get('title', ''),
                        'downloaded_count': len(downloaded_files),
                        'files': downloaded_files
                    }
                }
                self.send_response(response)
                
        except Exception as e:
            self.send_error(f'Playlist download error: {str(e)}', request_id)

    def handle_get_stream_url_from_link(self, params, request_id):
        """Get direct stream URL from a YouTube link"""
        try:
            url = params.get('url', '')
            
            if not url:
                self.send_error('url is required', request_id)
                return
            
            # Extract stream info
            # Use permissive format - MPV can handle any audio format
            stream_opts = {
                'format': 'bestaudio/best',
                'quiet': True,
                'no_warnings': True,
                'nocheckcertificate': True,
                'geo_bypass': True,
                'no_check_formats': True,
                'http_headers': {
                    'User-Agent': 'Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36',
                    'Accept': 'text/html,application/xhtml+xml,application/xml;q=0.9,*/*;q=0.8',
                    'Accept-Language': 'en-us,en;q=0.5',
                    'Sec-Fetch-Mode': 'navigate'
                },
                'extractor_args': {
                    'youtube': {
                        'player_client': ['android', 'web'],
                        'player_skip': ['webpage', 'configs']
                    }
                }
            }
            
            with yt_dlp.YoutubeDL(stream_opts) as ydl:
                info = ydl.extract_info(url, download=False)
                
                stream_url = info.get('url', '')
                
                # Detect which player client produced the URL and use matching headers
                if stream_url and '&c=ANDROID' in stream_url:
                    http_headers = {
                        'User-Agent': 'com.google.android.youtube/19.09.37 (Linux; U; Android 11) gzip',
                    }
                else:
                    http_headers = info.get('http_headers', {})
                
                response = {
                    'success': True,
                    'request_id': request_id,
                    'data': {
                        'stream_url': stream_url,
                        'title': info.get('title', ''),
                        'duration': info.get('duration', 0),
                        'video_id': info.get('id', ''),
                        'http_headers': http_headers
                    }
                }
                self.send_response(response)
                
        except Exception as e:
            self.send_error(f'Stream URL error: {str(e)}', request_id)
    
    def process_command(self, command_data):
        """Process incoming command"""
        try:
            command = command_data.get('command', '')
            params = command_data.get('params', {})
            request_id = command_data.get('request_id', None)
            
            if command == 'search':
                self.handle_search(params, request_id)
            
            elif command == 'get_stream_url':
                self.handle_get_stream_url(params, request_id)
            
            elif command == 'get_song_details':
                self.handle_get_song_details(params, request_id)
            
            elif command == 'get_album_details':
                self.handle_get_album_details(params, request_id)
            
            elif command == 'download':
                self.handle_download(params, request_id)
            
            elif command == 'set_download_directory':
                self.handle_set_download_directory(params, request_id)
            
            elif command == 'get_url_info':
                self.handle_get_url_info(params, request_id)
            
            elif command == 'download_playlist':
                self.handle_download_playlist(params, request_id)
            
            elif command == 'get_stream_url_from_link':
                self.handle_get_stream_url_from_link(params, request_id)
            
            elif command == 'ping':
                response = {
                    'success': True,
                    'request_id': request_id,
                    'data': 'pong'
                }
                self.send_response(response)
            
            else:
                self.send_error(f'Unknown command: {command}', request_id)
                
        except Exception as e:
            self.send_error(f'Command processing error: {str(e)}', command_data.get('request_id'))
    
    def run(self):
        """Main loop - read commands from stdin"""
        # Send ready signal
        self.send_response({'status': 'ready'})
        
        # Process commands
        for line in sys.stdin:
            try:
                line = line.strip()
                if not line:
                    continue
                
                command_data = json.loads(line)
                self.process_command(command_data)
                
            except json.JSONDecodeError as e:
                self.send_error(f'Invalid JSON: {str(e)}')
            except Exception as e:
                self.send_error(f'Unexpected error: {str(e)}')

if __name__ == '__main__':
    worker = MetroWinListWorker()
    worker.run()
