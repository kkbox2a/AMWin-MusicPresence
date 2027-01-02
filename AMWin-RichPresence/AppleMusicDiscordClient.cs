using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AMWin_RichPresence;
using DiscordRPC;
using Localisation = AMWin_RichPresence.Properties.Localisation;

internal class AppleMusicDiscordClient {
    public enum RPStatusDisplayOptions {
        Artist = 0, AppleMusic = 1, SongName = 2
     }

    public static RPStatusDisplayOptions StatusDisplayOptionFromIndex(int i) {
        return (RPStatusDisplayOptions)i;
    }

    public RPStatusDisplayOptions statusDisplayOptions;
    DiscordRpcClient? client;
    string discordClientID;
    bool YouTube => discordClientID == Constants.YouTubeId;
    bool enabled = false;
    Logger? logger;
    const int maxStringLength = 127;
    string? songLyrics = null;
    volatile bool isConnected = false;
    DiscordClientType preferredClient;

    public AppleMusicDiscordClient(
        string discordClientID,
        bool enabled = true,
        RPStatusDisplayOptions statusDisplayOptions = RPStatusDisplayOptions.SongName,
        Logger? logger = null,
        DiscordClientType preferredClient = DiscordClientType.Auto
    ) {
        this.discordClientID = discordClientID;
        this.enabled = enabled;
        this.statusDisplayOptions = statusDisplayOptions;
        this.logger = logger;
        this.preferredClient = preferredClient;

        if (enabled) {
            InitClient();
        }
    }

    internal static string TrimString(string str, int limit = maxStringLength) {
        if (str.Length <= limit) return str;
        int end = 0;
        foreach (int start in StringInfo.ParseCombiningCharacters(str)) {
            if (start > limit - 3) break;
            end = start;
        }
        return str[..end] + "...";
    }

    private string GetTrimmedArtistList(AppleMusicInfo amInfo) {
        if (amInfo.ArtistList?.Count > 1) {
            return $"{amInfo.ArtistList.First()}, Various Artists";
        } else {
            return amInfo.SongArtist; // TODO fix this so it always prevents string length violations
        }
    }

    public void SetPresence(AppleMusicInfo amInfo, bool showSmallImage, bool showBigImage, bool showAlbumTitle) {
        if (!enabled) {
            return;
        }

        var songName = TrimString(amInfo.SongName);
        var songArtist = amInfo.SongArtist.Length > maxStringLength ? GetTrimmedArtistList(amInfo) : amInfo.SongArtist;
        var songAlbum = TrimString(amInfo.SongAlbum);

        // hack to show 1-character song names
        while (songName.Length < 2) {
            songName += "\u0000";
        }
        //
        // hack to show 1-character album names
        while (songAlbum.Length < 2) {
            songAlbum += "\u0000";
        }

        // hack to show 1-character artist names
        while (songArtist.Length < 2) {
            songArtist += "\u0000";
        }

        // pick the subtitle format to show
        var statusDisplay = StatusDisplayType.Details;
        switch (statusDisplayOptions) {
            case RPStatusDisplayOptions.Artist:
                statusDisplay = StatusDisplayType.State;
                break;
            case RPStatusDisplayOptions.AppleMusic:
                statusDisplay = StatusDisplayType.Name;
                break;
            case RPStatusDisplayOptions.SongName:
                statusDisplay = StatusDisplayType.Details;
                break;
        }

        songArtist = TrimString(songArtist);
        // update lyrics
        if (AMWin_RichPresence.Properties.Settings.Default.EnableSyncLyrics && amInfo.SyncedLyrics != null) {
            var currentTime = amInfo.CurrentTime != null ? TimeSpan.FromSeconds((int)amInfo.CurrentTime) : (DateTime.UtcNow - (amInfo.PlaybackStart ?? DateTime.UtcNow));
            songLyrics = LRCLibClient.GetCurrentLyric(amInfo.SyncedLyrics, currentTime);
        } else {
            songLyrics = null;
        }

        try {
            var rp = new RichPresence() {
                Details = songName,
                State = songArtist,
                Assets = new Assets() {
                    LargeImageKey = (showBigImage ? amInfo.CoverArtUrl : null) ?? (YouTube ? "https://img.icons8.com/color/480/youtube-music.png" : Constants.DiscordAppleMusicImageKey),
                    LargeImageText = songLyrics ?? (showAlbumTitle ? songAlbum : ""),
                    SmallImageKey = "",
                    SmallImageText = ""
                },
                Type = ActivityType.Listening,
                StatusDisplay = statusDisplay,
            };

            var buttons = new List<Button>();

            if (amInfo.SongUrl != null) {
                buttons.Add(new Button() {
                    Label = YouTube ? "在 YouTube Music 聆聽" : Localisation.DiscordButton_ListenOnAppleMusic,
                    Url = amInfo.SongUrl
                });
            }

            if (amInfo.ArtistUrl != null) {
                buttons.Add(new Button() {
                    Label = Localisation.DiscordButton_ViewArtist,
                    Url = amInfo.ArtistUrl
                });
            }

            if (buttons.Count > 0) {
                rp.Buttons = buttons.ToArray();
            }

            if (YouTube) {
                if (showSmallImage && showBigImage && amInfo.CoverArtUrl != null)
                    rp.Assets.SmallImageKey = "https://img.icons8.com/color/480/youtube-music.png";
            } else if (amInfo.IsPaused) {
                rp.Assets.SmallImageKey = Constants.DiscordAppleMusicPauseImageKey ?? "";
            } else if (showSmallImage) {
                rp.Assets.SmallImageKey = ((!showBigImage || amInfo.CoverArtUrl == null) ? Constants.DiscordAppleMusicPlayImageKey : Constants.DiscordAppleMusicImageKey) ?? "";
            }

            // add timestamps, if they're there
            if (!amInfo.IsPaused && amInfo.PlaybackStart != null && amInfo.PlaybackEnd != null) {
                rp = rp.WithTimestamps(new Timestamps((DateTime)amInfo.PlaybackStart, (DateTime)amInfo.PlaybackEnd));
            }

            if (client == null) {
                logger?.Log($"Tried to set Discord RP, but no client");
            } else {
                if (YouTube) {
                    var current = new SentTrack(songName, songArtist, songAlbum, amInfo.CoverArtUrl, amInfo.SongUrl,
                        amInfo.PlaybackStart?.Ticks / TimeSpan.TicksPerSecond, amInfo.PlaybackEnd?.Ticks / TimeSpan.TicksPerSecond,
                        showSmallImage, showBigImage, showAlbumTitle, statusDisplayOptions);
                    long now = Environment.TickCount64;
                    bool retry = resend.Due(now);
                    if (isConnected && current == sent && !retry) return;
                    client.SetPresence(rp);
                    bool enriched = resend.Record(sent, current, now);
                    sent = current;
                    if (enriched || retry) logger?.Log(enriched ? "YouTube link added" : "YouTube link refresh");
                } else {
                    // Discord may normalize artwork keys in its ACK. Compare the
                    // requested card, not the server-mutated copy, on each poll.
                    var card = AppleCard.From(rp);
                    if (isConnected && card == appleSent) return;
                    if (isConnected && (card.Title != appleSent?.Title || card.Artist != appleSent?.Artist))
                        System.Threading.Interlocked.Exchange(ref pendingAck,
                            new AppleAck(card.Title, card.Artist, Environment.TickCount64));
                    client.SetPresence(rp);
                    appleSent = card;
                }
                cleared = false;
                // the IPC pipe can be down while the client keeps retrying, e.g. Discord
                // restarting, or the pipe dropping along with a dock change
                var what = isConnected ? "Set" : "Queued (not connected to Discord)";
                logger?.Log($"{what} Discord RP");
            }

            } catch (Exception ex) {
                logger?.Log($"Couldn't set Discord RP:\n{ex}");
            }

    }
    public void Enable() {
        if (enabled) {
            return;
        }
        enabled = true;
        InitClient();
    }
    private sealed record AppleAck(string? Title, string? Artist, long Started);
    private AppleAck? pendingAck;
    private volatile AppleCard? appleSent;
    internal sealed record AppleCard(string? Title, string? Artist, string? LargeKey, string? LargeText,
        string? SmallKey, StatusDisplayType Display, ulong? Start, ulong? End,
        string? FirstLabel, string? FirstUrl, string? SecondLabel, string? SecondUrl) {
        internal static AppleCard From(RichPresence rp) {
            var first = rp.Buttons?.ElementAtOrDefault(0);
            var second = rp.Buttons?.ElementAtOrDefault(1);
            return new(rp.Details, rp.State, rp.Assets?.LargeImageKey, rp.Assets?.LargeImageText,
                rp.Assets?.SmallImageKey, rp.StatusDisplay, rp.Timestamps?.StartUnixMilliseconds,
                rp.Timestamps?.EndUnixMilliseconds, first?.Label, first?.Url, second?.Label, second?.Url);
        }
    }

    internal sealed record SentTrack(string Title, string Artist, string Album, string? Image, string? Link,
        long? Start, long? End, bool Small, bool Large, bool ShowAlbum, RPStatusDisplayOptions Display);
    // A text-only IPC update can reach Discord before the video ID. Repeat only
    // the current enriched presence, never a captured payload from a previous song.
    internal sealed class LinkRefresh {
        private int remaining;
        private long next;
        internal bool Due(long now) => remaining > 0 && now >= next;
        // The bridge verifies the URL before it reaches us. Album and artist can
        // arrive with the URL or one poll later. Neither identifies a retry.
        internal bool Record(SentTrack? previous, SentTrack current, long now) {
            bool enriched = previous is { Link: null } && current.Link != null;
            if (previous == null || previous.Link != current.Link) Reset(enriched, now);
            else if (Due(now)) Advance(now);
            return enriched;
        }
        internal void Reset(bool enriched, long now) {
            remaining = enriched ? 2 : 0;
            next = now + 5500;
        }
        internal void Advance(long now) {
            remaining--;
            next = now + 7500;
        }
    }
    private readonly LinkRefresh resend = new();
    private SentTrack? sent;
    private bool cleared;
    public void ClearDuringTransition() {
        if (!enabled || cleared) return;
        client?.ClearPresence();
        sent = null;
        appleSent = null;
        System.Threading.Interlocked.Exchange(ref pendingAck, null);
        resend.Reset(false, 0);
        cleared = true;
    }
    public void Disable() {
        if (!enabled) {
            return;
        }
        enabled = false;
        client?.ClearPresence();
        DeinitClient();
    }
    public void SetPreferredClient(DiscordClientType newClient) {
        if (preferredClient == newClient) {
            return;
        }
        preferredClient = newClient;

        if (enabled) {
            client?.ClearPresence();
            DeinitClient();
            InitClient();
        }
    }
    private void InitClient() {
        int pipe = -1;
        if (preferredClient != DiscordClientType.Auto) {
            var resolved = DiscordPipeFinder.FindPipeForClient(preferredClient, logger);
            if (resolved != null) {
                pipe = resolved.Value;
            }
        }
        client = new DiscordRpcClient(discordClientID, pipe: pipe, logger: logger);
        // Compare outgoing cards before the library merges incoming ACK fields.
        client.SkipIdenticalPresence = false;
        client.OnError += (_, _) => appleSent = null;
        if (!YouTube) client.OnPresenceUpdate += (_, message) => {
            var pending = System.Threading.Volatile.Read(ref pendingAck);
            if (pending == null || message.Presence?.Details != pending.Title || message.Presence?.State != pending.Artist)
                return;
            if (ReferenceEquals(System.Threading.Interlocked.CompareExchange(ref pendingAck, null, pending), pending))
                logger?.Log($"Apple RPC reply observed after {Environment.TickCount64 - pending.Started}ms");
        };
        client.OnReady += (_, _) => isConnected = true;
        client.OnConnectionFailed += (_, _) => isConnected = false;
        client.OnClose += (_, _) => isConnected = false;
        client.Initialize();
    }
    private void DeinitClient() {
        sent = null;
        appleSent = null;
        System.Threading.Interlocked.Exchange(ref pendingAck, null);
        resend.Reset(false, 0);
        isConnected = false;
        if (client != null) {
            client.Deinitialize();
            client.Dispose();
            client = null;
        }
    }
}
