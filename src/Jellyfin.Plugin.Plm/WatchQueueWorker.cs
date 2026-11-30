using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.Session;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Plm.Core;
using System.Collections.Concurrent;
namespace Jellyfin.Plugin.Plm;
public sealed class WatchQueueWorker(ISessionManager sessions,LibraryStore store,ILogger<WatchQueueWorker> log):IHostedService
{
 private readonly ConcurrentDictionary<(Guid User,Guid Item,string Session),string> active=new();
 public Task StartAsync(CancellationToken token){sessions.PlaybackStart+=Start;sessions.PlaybackProgress+=Start;sessions.PlaybackStopped+=Stop;return Task.CompletedTask;}
 public Task StopAsync(CancellationToken token){sessions.PlaybackStart-=Start;sessions.PlaybackProgress-=Start;sessions.PlaybackStopped-=Stop;active.Clear();return Task.CompletedTask;}
 private void Start(object? sender,PlaybackProgressEventArgs e){try{foreach(var user in e.Users){var generation=store.WatchGeneration(user.Id,e.Item.Id);if(generation!=null){active.TryAdd((user.Id,e.Item.Id,e.Session.Id),generation);if(active.TryGetValue((user.Id,e.Item.Id,e.Session.Id),out var captured))store.WatchProgress(user.Id,e.Item.Id,captured,e.PlaybackPositionTicks??0);}}}catch(Exception ex){log.LogError(ex,"Unable to capture watch queue playback");}}
 private void Stop(object? sender,PlaybackStopEventArgs e){try{foreach(var user in e.Users){if(active.TryRemove((user.Id,e.Item.Id,e.Session.Id),out var generation)){if(e.PlaybackPositionTicks is long position)store.WatchProgress(user.Id,e.Item.Id,generation,position);if(e.PlayedToCompletion)store.CompleteWatch(user.Id,e.Item.Id,generation);}}}catch(Exception ex){log.LogError(ex,"Unable to complete watch queue playback");}}
}
