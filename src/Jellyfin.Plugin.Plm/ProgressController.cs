using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.TV;
using Jellyfin.Data.Enums;
using Jellyfin.Database.Implementations.Enums;
using Microsoft.Extensions.Hosting;
using Plm.Core;
namespace Jellyfin.Plugin.Plm;
public sealed record ProgressEpisode(Guid ItemId,string Name,int? Season,int? Number,long PositionTicks,long DurationTicks,bool Played);
public sealed record ProgressSummary(Guid ItemId,string Kind,long PositionTicks,long DurationTicks,int Total,int Completed,int InProgress,bool Rewatch);
public sealed class ProgressReader(ILibraryManager library,IUserManager users,IUserDataManager data,LibraryStore store):IHostedService
{
 private readonly System.Collections.Concurrent.ConcurrentDictionary<(Guid,Guid),(DateTime At,ProgressEpisode[] Items)> cache=new();
 public Task StartAsync(CancellationToken t){data.UserDataSaved+=Changed;library.ItemUpdated+=LibraryChanged;library.ItemAdded+=LibraryChanged;library.ItemRemoved+=LibraryChanged;return Task.CompletedTask;}
 public Task StopAsync(CancellationToken t){data.UserDataSaved-=Changed;library.ItemUpdated-=LibraryChanged;library.ItemAdded-=LibraryChanged;library.ItemRemoved-=LibraryChanged;cache.Clear();return Task.CompletedTask;}
 private void Changed(object? s,UserDataSaveEventArgs e){foreach(var k in cache.Keys.Where(k=>k.Item1==e.UserId))cache.TryRemove(k,out _);}
 private void LibraryChanged(object? s,ItemChangeEventArgs e)=>cache.Clear();
 private BaseItem Visible(Guid owner,Guid id){var u=users.GetUserById(owner)??throw new UnauthorizedAccessException();var i=library.GetItemById(id);if(i==null||!i.IsVisibleStandalone(u))throw new CollectionMissingException();return i;}
 public ProgressEpisode[] Episodes(Guid owner,Guid id){var parent=Visible(owner,id);if(parent is not Series and not Season)throw new ArgumentException();var u=users.GetUserById(owner)!;
  if(cache.TryGetValue((owner,id),out var hit)&&DateTime.UtcNow-hit.At<TimeSpan.FromSeconds(15))return hit.Items.Where(e=>library.GetItemById(e.ItemId)?.IsVisibleStandalone(u)==true).ToArray();
  var items=library.GetItemsResult(new InternalItemsQuery(u){Parent=parent as Folder,Recursive=true,IncludeItemTypes=[BaseItemKind.Episode],IsVirtualItem=false,EnableTotalRecordCount=false,OrderBy=[(ItemSortBy.ParentIndexNumber,SortOrder.Ascending),(ItemSortBy.IndexNumber,SortOrder.Ascending)]}).Items.OfType<Episode>().Where(i=>i.IsVisibleStandalone(u)&&!string.IsNullOrEmpty(i.Path)).ToArray();
  var displays=new CatalogAccess(library,users,data).Displays(owner,items.Select(i=>i.Id).ToArray());var seen=new HashSet<Guid>();var result=new List<ProgressEpisode>();var states=store.WatchStates(owner);
  foreach(var i in items){var key=displays.GetValueOrDefault(i.Id,i.Id);if(!seen.Add(key))continue;var d=data.GetUserData(u,i);var position=states.TryGetValue(key,out var state)&&state.Pending?(state.Position??((d?.Played??false)?0:(d?.PlaybackPositionTicks??0))):(d?.PlaybackPositionTicks??0);result.Add(new(key,i.Name,i.ParentIndexNumber,i.IndexNumber,Math.Max(0,position),i.RunTimeTicks??0,(d?.Played??false)));}
  if(cache.Count>1000)cache.Clear();var rows=result.ToArray();cache[(owner,id)]=(DateTime.UtcNow,rows);return rows;
 }
 public ProgressSummary Summary(Guid owner,Guid id){var i=Visible(owner,id);var u=users.GetUserById(owner)!;var d=data.GetUserData(u,i);
  if(i is Series or Season){var eps=Episodes(owner,id);var states=store.WatchStates(owner);return new(id,i.GetType().Name,0,0,eps.Length,eps.Count(e=>e.Played),eps.Count(e=>e.PositionTicks>0&&e.PositionTicks<e.DurationTicks&&(!e.Played||states.TryGetValue(e.ItemId,out var state)&&state.Pending)),false);}
  var rewatch=store.WatchPending(owner,id)==true;var position=rewatch?store.WatchPosition(owner,id)??((d?.Played??false)?0:(d?.PlaybackPositionTicks??0)):(d?.PlaybackPositionTicks??0);
  return new(id,i.GetType().Name,Math.Max(0,(d?.Played??false)&&!rewatch?0:position),i.RunTimeTicks??0,0,0,0,rewatch&&(d?.Played??false));
 }
 public ProgressEpisode[] Pending(Guid owner,Guid id){var states=store.WatchStates(owner);return Episodes(owner,id).Where(e=>e.PositionTicks>0&&e.PositionTicks<e.DurationTicks&&(!e.Played||(states.TryGetValue(e.ItemId,out var state)&&state.Pending))).ToArray();}
}
[ApiController][Authorize][Route("PLM/v1/me/progress")][ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public sealed class ProgressController(ProgressReader reader):ControllerBase
{
 private Guid Owner=>Guid.TryParse(User.FindFirst("Jellyfin-UserId")?.Value,out var id)&&id!=Guid.Empty?id:throw new UnauthorizedAccessException();
 private IActionResult Handle(Func<object> f){Response.Headers.CacheControl="private, no-store";try{return Ok(f());}catch(CollectionMissingException){return NotFound();}catch(UnauthorizedAccessException){return Unauthorized();}catch(ArgumentException){return BadRequest();}}
 [HttpGet]public IActionResult Get(string ids)=>Handle(()=>{var parts=ids.Split(',',StringSplitOptions.RemoveEmptyEntries);if(parts.Length is <1 or >200||parts.Any(s=>!Guid.TryParse(s,out var id)||id==Guid.Empty))throw new ArgumentException();var owner=Owner;var rows=new List<ProgressSummary>();foreach(var id in parts.Select(Guid.Parse).Distinct()){try{rows.Add(reader.Summary(owner,id));}catch(CollectionMissingException){}}return rows.ToArray();});
 [HttpGet("{id:guid}/in-progress")]public IActionResult Episodes(Guid id,int startIndex=0,int limit=20)=>Handle(()=>{if(startIndex<0||limit is <1 or >20)throw new ArgumentException();var rows=reader.Pending(Owner,id);return new{TotalRecordCount=rows.Length,Items=rows.Skip(startIndex).Take(limit).ToArray()};});
}
