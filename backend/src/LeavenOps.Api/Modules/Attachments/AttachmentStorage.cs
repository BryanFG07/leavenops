namespace LeavenOps.Api.Modules.Attachments;

// Files on disk under Storage:AttachmentsPath (a Docker volume in production), named by a random
// key so a client never chooses a path.
public class AttachmentStorage
{
    private readonly string _root;

    public AttachmentStorage(IConfiguration config, IWebHostEnvironment env)
    {
        var path = config["Storage:AttachmentsPath"] ?? "data/attachments";
        _root = Path.GetFullPath(Path.IsPathRooted(path) ? path : Path.Combine(env.ContentRootPath, path));
        Directory.CreateDirectory(_root);
    }

    // A failed copy (client gone, disk full) leaves no partial file behind.
    public async Task SaveAsync(string key, Stream content)
    {
        try
        {
            await using var file = new FileStream(PathFor(key), FileMode.CreateNew, FileAccess.Write);
            await content.CopyToAsync(file);
        }
        catch
        {
            Delete(key);
            throw;
        }
    }

    public Stream? Open(string key)
    {
        var path = PathFor(key);
        return File.Exists(path) ? new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read) : null;
    }

    public void Delete(string key)
    {
        var path = PathFor(key);
        if (File.Exists(path)) File.Delete(path);
    }

    private string PathFor(string key)
    {
        if (key.Length != 32 || !key.All(char.IsAsciiHexDigitLower)) throw new ArgumentException("Invalid storage key.", nameof(key));
        return Path.Combine(_root, key);
    }

    // Accepted types are detected from the first bytes, never from the name or the client's header.
    public static async Task<string?> DetectContentTypeAsync(Stream stream)
    {
        var header = new byte[12];
        var read = 0;
        while (read < header.Length)
        {
            var n = await stream.ReadAsync(header.AsMemory(read));
            if (n == 0) break;
            read += n;
        }

        if (read >= 3 && header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF) return "image/jpeg";
        if (read >= 8 && header.AsSpan(0, 8).SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A })) return "image/png";
        if (read >= 12 && header.AsSpan(0, 4).SequenceEqual("RIFF"u8) && header.AsSpan(8, 4).SequenceEqual("WEBP"u8)) return "image/webp";
        if (read >= 5 && header.AsSpan(0, 5).SequenceEqual("%PDF-"u8)) return "application/pdf";
        return null;
    }
}
