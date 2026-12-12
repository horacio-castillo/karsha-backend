using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using TarjetasPro.Api.Security;
using TarjetasPro.Application.Auth;
using TarjetasPro.Infrastructure.Identity;

namespace TarjetasPro.Api.Controllers;

/// <summary>Perfil de la persona con sesión: nombre y foto. Lo puede usar cualquier usuario.</summary>
[ApiController]
[Route("api/me")]
[Authorize]
public class MeController(UserManager<ApplicationUser> users, IAuthService auth, IWebHostEnvironment env, TarjetasPro.Api.Storage.UploadStore store) : ControllerBase
{
    private const long MaxBytes = 12 * 1024 * 1024; // se acepta pesada: ImageSniffer la reduce antes de guardarla

    public record UpdateProfileRequest(string FullName);

    [HttpPut]
    public async Task<IActionResult> Update(UpdateProfileRequest request)
    {
        var name = (request.FullName ?? "").Trim();
        if (name.Length is < 2 or > 100) return BadRequest(new { errors = new[] { "Escribe tu nombre (de 2 a 100 letras)." } });
        if (name.IndexOfAny(['<', '>']) >= 0) return BadRequest(new { errors = new[] { "Tu nombre no puede llevar los signos < o >." } });
        var user = await Current();
        if (user is null) return Unauthorized();
        user.FullName = name;
        await users.UpdateAsync(user);
        return Ok(await auth.GetUserAsync(user.Id));
    }

    [HttpPost("avatar")]
    [RequestSizeLimit(MaxBytes + 64 * 1024)]
    public async Task<IActionResult> UploadAvatar(IFormFile file)
    {
        var user = await Current();
        if (user is null) return Unauthorized();
        var saved = await ImageSniffer.SaveAsync(file, Path.Combine(env.WebRootPath, "uploads"), MaxBytes);
        if (saved.Error is not null) return BadRequest(new { errors = new[] { saved.Error } });
        var old = user.AvatarUrl;
        await store.PushAsync(saved.FileName!);
        user.AvatarUrl = $"/uploads/{saved.FileName}";
        await users.UpdateAsync(user);
        await DeleteOld(old);
        return Ok(await auth.GetUserAsync(user.Id));
    }

    [HttpDelete("avatar")]
    public async Task<IActionResult> RemoveAvatar()
    {
        var user = await Current();
        if (user is null) return Unauthorized();
        var old = user.AvatarUrl;
        user.AvatarUrl = null;
        await users.UpdateAsync(user);
        await DeleteOld(old);
        return Ok(await auth.GetUserAsync(user.Id));
    }

    private async Task<ApplicationUser?> Current()
    {
        var id = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        return Guid.TryParse(id, out var g) ? await users.FindByIdAsync(g.ToString()) : null;
    }

    /// <summary>Borra la foto anterior, en disco o en Blob (solo archivos propios de /uploads).</summary>
    private Task DeleteOld(string? url)
    {
        if (url is null || !url.StartsWith("/uploads/", StringComparison.Ordinal) || url.Contains("..")) return Task.CompletedTask;
        return store.DeleteAsync(Path.GetFileName(url));
    }
}
