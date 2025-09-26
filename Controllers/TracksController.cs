// Controllers/TracksController.cs (REPLACE your existing one)
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MusicStreamingAPI.Data;
using MusicStreamingAPI.Models;

namespace MusicStreamingAPI.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class TracksController : ControllerBase
    {
        private readonly MusicDbContext _context;

        public TracksController(MusicDbContext context)
        {
            _context = context;
        }

        // GET: api/tracks - Get all tracks (public discovery)
        [HttpGet]
        public async Task<ActionResult<List<object>>> GetTracks([FromQuery] string? search = null, [FromQuery] int? userId = null)
        {
            var query = _context.Tracks.Include(t => t.User).AsQueryable();

            // Filter by user if specified
            if (userId.HasValue)
            {
                query = query.Where(t => t.UserId == userId.Value);
            }

            // Search functionality
            if (!string.IsNullOrEmpty(search))
            {
                var searchLower = search.ToLower();
                query = query.Where(t => 
                    t.Title.ToLower().Contains(searchLower) ||
                    t.Artist.ToLower().Contains(searchLower) ||
                    t.Album.ToLower().Contains(searchLower) ||
                    t.User.Username.ToLower().Contains(searchLower));
            }

            var tracks = await query
                .OrderByDescending(t => t.CreatedAt)
                .Take(100) // Limit results for performance
                .Select(t => new {
                    id = t.Id,
                    title = t.Title,
                    artist = t.Artist,
                    album = t.Album,
                    duration = t.Duration,
                    fileName = t.FileName,
                    fileSize = t.FileSize,
                    userId = t.UserId,
                    username = t.User.Username,
                    createdAt = t.CreatedAt
                })
                .ToListAsync();

            return Ok(tracks);
        }

        // GET: api/tracks/recent - Get recently uploaded tracks (public feed)
        [HttpGet("recent")]
        public async Task<ActionResult<List<object>>> GetRecentTracks([FromQuery] int limit = 20)
        {
            var tracks = await _context.Tracks
                .Include(t => t.User)
                .OrderByDescending(t => t.CreatedAt)
                .Take(limit)
                .Select(t => new {
                    id = t.Id,
                    title = t.Title,
                    artist = t.Artist,
                    album = t.Album,
                    duration = t.Duration,
                    userId = t.UserId,
                    username = t.User.Username,
                    createdAt = t.CreatedAt
                })
                .ToListAsync();

            return Ok(tracks);
        }

        // GET: api/tracks/popular - Get most played tracks (placeholder for now)
        [HttpGet("popular")]
        public async Task<ActionResult<List<object>>> GetPopularTracks([FromQuery] int limit = 20)
        {
            // For now, just return recent tracks. In a real app, you'd track play counts
            var tracks = await _context.Tracks
                .Include(t => t.User)
                .OrderByDescending(t => t.CreatedAt)
                .Take(limit)
                .Select(t => new {
                    id = t.Id,
                    title = t.Title,
                    artist = t.Artist,
                    album = t.Album,
                    duration = t.Duration,
                    userId = t.UserId,
                    username = t.User.Username,
                    createdAt = t.CreatedAt
                })
                .ToListAsync();

            return Ok(tracks);
        }

        // GET: api/tracks/search - Dedicated search endpoint
        [HttpGet("search")]
        public async Task<ActionResult<object>> SearchTracks([FromQuery] string query, [FromQuery] int limit = 50)
        {
            if (string.IsNullOrEmpty(query))
            {
                return BadRequest("Search query is required");
            }

            var searchLower = query.ToLower();
            
            var tracks = await _context.Tracks
                .Include(t => t.User)
                .Where(t => 
                    t.Title.ToLower().Contains(searchLower) ||
                    t.Artist.ToLower().Contains(searchLower) ||
                    t.Album.ToLower().Contains(searchLower))
                .OrderByDescending(t => t.CreatedAt)
                .Take(limit)
                .Select(t => new {
                    id = t.Id,
                    title = t.Title,
                    artist = t.Artist,
                    album = t.Album,
                    duration = t.Duration,
                    userId = t.UserId,
                    username = t.User.Username,
                    createdAt = t.CreatedAt
                })
                .ToListAsync();

            var users = await _context.Users
                .Where(u => u.Username.ToLower().Contains(searchLower))
                .Take(10)
                .Select(u => new {
                    id = u.Id,
                    username = u.Username,
                    email = u.Email,
                    createdAt = u.CreatedAt,
                    trackCount = u.Tracks.Count
                })
                .ToListAsync();

            var playlists = await _context.Playlists
                .Include(p => p.User)
                .Include(p => p.Tracks)
                .Where(p => 
                    p.Name.ToLower().Contains(searchLower) ||
                    p.Description.ToLower().Contains(searchLower))
                .Take(10)
                .Select(p => new {
                    id = p.Id,
                    name = p.Name,
                    description = p.Description,
                    userId = p.UserId,
                    username = p.User.Username,
                    trackCount = p.Tracks.Count,
                    createdAt = p.CreatedAt
                })
                .ToListAsync();

            return Ok(new {
                tracks,
                users,
                playlists,
                query
            });
        }

        // POST: api/tracks (for manual track creation without files)
        [HttpPost]
        public async Task<ActionResult<Track>> CreateTrack(Track track)
        {
            _context.Tracks.Add(track);
            await _context.SaveChangesAsync();
            
            return CreatedAtAction(nameof(GetTrack), new { id = track.Id }, track);
        }

        // GET: api/tracks/{id}
        [HttpGet("{id}")]
        public async Task<ActionResult<object>> GetTrack(int id)
        {
            var track = await _context.Tracks
                .Include(t => t.User)
                .FirstOrDefaultAsync(t => t.Id == id);
            
            if (track == null)
            {
                return NotFound();
            }
            
            var result = new {
                id = track.Id,
                title = track.Title,
                artist = track.Artist,
                album = track.Album,
                duration = track.Duration,
                fileName = track.FileName,
                fileSize = track.FileSize,
                userId = track.UserId,
                username = track.User.Username,
                createdAt = track.CreatedAt
            };
            
            return Ok(result);
        }

        // GET: api/tracks/{id}/stream - Stream audio file
        [HttpGet("{id}/stream")]
        public async Task<IActionResult> StreamTrack(int id)
        {
            var track = await _context.Tracks.FindAsync(id);
            
            if (track == null || string.IsNullOrEmpty(track.FilePath))
            {
                return NotFound("Track or file not found");
            }

            if (!System.IO.File.Exists(track.FilePath))
            {
                return NotFound("Audio file not found on disk");
            }

            var fileStream = new FileStream(track.FilePath, FileMode.Open, FileAccess.Read);
            var contentType = GetContentType(track.FilePath);
            
            return File(fileStream, contentType, enableRangeProcessing: true);
        }

        // DELETE: api/tracks/{id} - Delete track (only if you own it)
        [HttpDelete("{id}")]
        public async Task<ActionResult> DeleteTrack(int id)
        {
            var track = await _context.Tracks.FindAsync(id);
            if (track == null)
                return NotFound();

            // In a real app, you'd verify the user owns this track via JWT
            // For now, we'll use a simple header check
            var userIdHeader = Request.Headers["UserId"].FirstOrDefault();
            if (string.IsNullOrEmpty(userIdHeader) || !int.TryParse(userIdHeader, out int userId))
            {
                return Unauthorized("UserId header required");
            }

            if (track.UserId != userId)
            {
                return Forbid("You can only delete your own tracks");
            }

            // Delete the file from disk
            if (!string.IsNullOrEmpty(track.FilePath) && System.IO.File.Exists(track.FilePath))
            {
                System.IO.File.Delete(track.FilePath);
            }

            _context.Tracks.Remove(track);
            await _context.SaveChangesAsync();

            return Ok(new { message = "Track deleted successfully" });
        }

        private string GetContentType(string filePath)
        {
            var extension = Path.GetExtension(filePath).ToLowerInvariant();
            return extension switch
            {
                ".mp3" => "audio/mpeg",
                ".wav" => "audio/wav",
                ".m4a" => "audio/mp4",
                ".flac" => "audio/flac",
                _ => "application/octet-stream"
            };
        }
    }
}