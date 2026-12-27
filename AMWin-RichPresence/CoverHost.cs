using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Windows.Storage.Streams;

namespace AMWin_RichPresence;

// Called serially by WatchMusic. No local files, credentials, or persistent listening history.
internal sealed class CoverHost {
    private static readonly HttpClient http = new(new HttpClientHandler {
        AllowAutoRedirect = false, UseCookies = false
    }) { Timeout = TimeSpan.FromSeconds(8), MaxResponseContentBufferSize = 2_097_152 };
    private record Item(string Page, DateTime Expires, string? Direct, DateTime Refresh);
    private readonly Dictionary<string, Item> cache = new();
    private DateTime retry;
    private string? lastHash;
    private byte[]? lastPng;
    private static readonly Regex PagePattern = new(@"\Ahttps://tmpfiles\.org/([a-zA-Z0-9_-]{5,40})/cover\.png\z");
    internal static string? Direct(string page, string html) {
        var match = PagePattern.Match(page);
        if (!match.Success) return null;
        var link = Regex.Match(html, @"https://tmpfiles\.org/dl/[0-9]{10}\.[a-f0-9]{8,64}/" +
            Regex.Escape(match.Groups[1].Value) + @"/cover\.png(?=""|')");
        return link.Success ? link.Value : null;
    }

    internal static byte[] Square(Stream stream) {
        var decoder = BitmapDecoder.Create(stream, BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.None);
        if (decoder is not (PngBitmapDecoder or JpegBitmapDecoder)) throw new InvalidDataException();
        var frame = decoder.Frames[0];
        var w = frame.PixelWidth;
        var h = frame.PixelHeight;
        if (Math.Min(w,h) < 24 || Math.Max(w,h) > 2048) throw new InvalidDataException();
        var side = Math.Min(w,h);
        var crop = new CroppedBitmap(frame, new Int32Rect((w-side)/2,(h-side)/2,side,side));
        var scale = 256d/side;
        var image = new TransformedBitmap(crop, new ScaleTransform(scale,scale));
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(image, null, null, null));
        using var output = new MemoryStream();
        encoder.Save(output);
        return output.ToArray();
    }

    internal async Task<string?> Resolve(IRandomAccessStreamReference thumbnail, Func<bool> allowed) {
        if (DateTime.UtcNow < retry || !allowed()) return null;
        using var input = await thumbnail.OpenReadAsync();
        if (input.Size is 0 or > 2097152) return null;
        using var stream = input.AsStreamForRead();
        var raw = Convert.ToHexString(SHA256.HashData(stream));
        if (raw != lastHash || lastPng == null) {
            stream.Position = 0;
            lastPng = Square(stream);
            lastHash = raw;
        }
        return await Publish(lastPng, allowed);
    }

    internal async Task<string?> Publish(byte[] png, Func<bool> allowed) {
        var key = Convert.ToHexString(SHA256.HashData(png));
        var now = DateTime.UtcNow;
        if (!allowed() || now < retry) return null;
        if (!cache.TryGetValue(key, out var item) || item.Expires <= now) {
            retry = now.AddSeconds(30);
            using var form = new MultipartFormDataContent();
            var file = new ByteArrayContent(png);
            file.Headers.ContentType = new("image/png");
            form.Add(file, "file", "cover.png");
            form.Add(new StringContent("3600"), "expire");
            using var response = await http.PostAsync("https://tmpfiles.org/api/v1/upload",form);
            response.EnsureSuccessStatusCode();
            using var result = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync());
            var page = result.RootElement.GetProperty("data").GetProperty("url").GetString();
            if (page == null || !PagePattern.IsMatch(page)) return null;
            if (cache.Count >= 128) cache.Remove(cache.Keys.First());
            item = cache[key] = new(page, now.AddMinutes(55), null, now);
        }
        if (item.Refresh > now) return item.Direct;
        retry = now.AddSeconds(15);
        var link = Direct(item.Page, await http.GetStringAsync(item.Page));
        if (link == null || !allowed()) return null;
        var check = await http.GetByteArrayAsync(link);
        if (!check.SequenceEqual(png)) return null;
        cache[key] = item with { Direct = link, Refresh = now.AddMinutes(4) };
        retry = default;
        return link;
    }
}
