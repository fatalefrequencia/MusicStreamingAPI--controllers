// Controllers/PlaylistController.cs
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MusicStreamingAPI.Data;
using MusicStreamingAPI.Models;

namespace MusicStreamingAPI.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class PlaylistController : ControllerBase
    {
        private readonly MusicDbContext _context;

        public PlaylistController(MusicDbContext context)
        {
            _context = context;
        }

        // GET: api/playlist/user/{userId} - Get user's playlists
        [HttpGet("user/{userId}")]
        public async Task<ActionResult<List<object>>> GetUserPlaylists(int userId)
        {
            var playlists = await _context.Playlists
                .Where(p => p.UserId == userId)
                .Include(p => p.User)
                .Include(p => p.Tracks)
                .Select(p => new {
                    id = p.Id,
                    name = p.Name,
                    description = p.Description,
                    userId = p.UserId,
                    username = p.User.Username,
                    trackCount = p.Tracks.Count,
                    createdAt = p.CreatedAt,
                    updatedAt = p.UpdatedAt
                })
                .ToListAsync();

            return Ok(playlists);
        }

        // GET: api/playlist/public - Get all public playlists
        [HttpGet("public")]
        public async Task<ActionResult<List<object>>> GetPublicPlaylists()
        {
            var playlists = await _context.Playlists
                .Include(p => p.User)
                .Include(p => p.Tracks)
                .Select(p => new {
                    id = p.Id,
                    name = p.Name,
                    description = p.Description,
                    userId = p.UserId,
                    username = p.User.Username,
                    trackCount = p.Tracks.Count,
                    createdAt = p.CreatedAt,
                    updatedAt = p.UpdatedAt
                })
                .OrderByDescending(p => p.updatedAt)
                .Take(50) // Limit to recent 50 playlists
                .ToListAsync();

            return Ok(playlists);
        }

        // GET: api/playlist/{id} - Get specific playlist with tracks
        [HttpGet("{id}")]
        public async Task<ActionResult<object>> GetPlaylist(int id)
        {
            var playlist = await _context.Playlists
                .Include(p => p.User)
                .Include(p => p.Tracks)
                    .ThenInclude(t => t.User)
                .FirstOrDefaultAsync(p => p.Id == id);

            if (playlist == null)
                return NotFound();

            var result = new {
                id = playlist.Id,
                name = playlist.Name,
                description = playlist.Description,
                userId = playlist.UserId,
                username = playlist.User.Username,
                createdAt = playlist.CreatedAt,
                updatedAt = playlist.UpdatedAt,
                tracks = playlist.Tracks.Select(t => new {
                    id = t.Id,
                    title = t.Title,
                    artist = t.Artist,
                    album = t.Album,
                    duration = t.Duration,
                    userId = t.UserId,
                    username = t.User.Username,
                    createdAt = t.CreatedAt
                })
            };

            return Ok(result);
        }

        // POST: api/playlist - Create new playlist
        [HttpPost]
        public async Task<ActionResult<object>> CreatePlaylist([FromBody] CreatePlaylistRequest request)
        {
            // For now, we'll use a simple userId parameter. In a real app, this would come from JWT token
            var userId = Request.Headers["UserId"].FirstOrDefault();
            if (string.IsNullOrEmpty(userId) || !int.TryParse(userId, out int userIdInt))
            {
                return BadRequest("UserId header required");
            }

            var user = await _context.Users.FindAsync(userIdInt);
            if (user == null)
                return BadRequest("Invalid user");

            var playlist = new Playlist
            {
                Name = request.Name,
                Description = request.Description,
                UserId = userIdInt,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };

            _context.Playlists.Add(playlist);
            await _context.SaveChangesAsync();

            return Ok(new {
                id = playlist.Id,
                name = playlist.Name,
                description = playlist.Description,
                userId = playlist.UserId,
                username = user.Username,
                trackCount = 0,
                createdAt = playlist.CreatedAt,
                updatedAt = playlist.UpdatedAt
            });
        }

        // POST: api/playlist/{id}/tracks - Add track to playlist
        [HttpPost("{id}/tracks")]
        public async Task<ActionResult> AddTrackToPlaylist(int id, [FromBody] AddTrackToPlaylistRequest request)
        {
            var playlist = await _context.Playlists
                .Include(p => p.Tracks)
                .FirstOrDefaultAsync(p => p.Id == id);

            if (playlist == null)
                return NotFound("Playlist not found");

            var track = await _context.Tracks.FindAsync(request.TrackId);
            if (track == null)
                return NotFound("Track not found");

            if (playlist.Tracks.Any(t => t.Id == request.TrackId))
                return BadRequest("Track already in playlist");

            playlist.Tracks.Add(track);
            playlist.UpdatedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();

            return Ok(new { message = "Track added to playlist" });
        }

        // DELETE: api/playlist/{playlistId}/tracks/{trackId} - Remove track from playlist
        [HttpDelete("{playlistId}/tracks/{trackId}")]
        public async Task<ActionResult> RemoveTrackFromPlaylist(int playlistId, int trackId)
        {
            var playlist = await _context.Playlists
                .Include(p => p.Tracks)
                .FirstOrDefaultAsync(p => p.Id == playlistId);

            if (playlist == null)
                return NotFound("Playlist not found");

            var track = playlist.Tracks.FirstOrDefault(t => t.Id == trackId);
            if (track == null)
                return NotFound("Track not in playlist");

            playlist.Tracks.Remove(track);
            playlist.UpdatedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();

            return Ok(new { message = "Track removed from playlist" });
        }

        // DELETE: api/playlist/{id} - Delete playlist
        [HttpDelete("{id}")]
        public async Task<ActionResult> DeletePlaylist(int id)
        {
            var playlist = await _context.Playlists.FindAsync(id);
            if (playlist == null)
                return NotFound();

            _context.Playlists.Remove(playlist);
            await _context.SaveChangesAsync();

            return Ok(new { message = "Playlist deleted" });
        }
    }
}