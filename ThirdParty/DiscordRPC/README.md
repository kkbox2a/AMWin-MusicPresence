# Discord RPC

Source from [Lachee/discord-rpc-csharp v1.6.2](https://github.com/Lachee/discord-rpc-csharp/tree/25dc4c2006ba9a1689a693f20d44e28ff5ced5a8/DiscordRPC), commit 25dc4c2006ba9a1689a693f20d44e28ff5ced5a8. See [MIT license](LICENSE).

AMWin patches RpcConnection.cs and DiscordRpcClient.cs to send only the latest requested activity on READY, including a pending clear. Enqueuing a command wakes the writer without waiting for the idle poll. The writer sends the final clear before closing a connected pipe on normal shutdown. Run the offline regression with `dotnet run --project tests/RpcReconnect` before replacing the library. The local project targets the desktop client's .NET version. No upstream build scripts or assets are required.

DiscordRichPresence 1.6.1.70 throws in Assets.Merge when Discord omits an image key. The upstream fix is in the tagged source. Switch back to a published NuGet package once it includes this fix and passes the missing-key regression test.
