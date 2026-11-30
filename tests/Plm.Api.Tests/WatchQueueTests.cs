using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Plm.Core;
using Jellyfin.Plugin.Plm;
using Xunit;
namespace Plm.Api.Tests;
public sealed partial class HttpPrivacyTests
{
 [Fact]public async Task RewatchPreservesHistoryAndIsIdempotentAndPrivate(){
  using var a=Client(_a);using var b=Client(_b);var store=_host.Services.GetRequiredService<LibraryStore>();var catalog=(FixtureCatalog)_host.Services.GetRequiredService<ICatalogAccess>();var item=Guid.NewGuid();catalog.Cards[item]=new(item,"catalogued","Seen","Movie",[],true,0);
  var queue=store.Create(_a,"queue",true);var operation=Guid.NewGuid();var body=new{revision=queue.Revision,itemIds=new[]{item},operationId=operation};
  (await a.PostAsJsonAsync("/PLM/v1/me/watch-later/enqueue",body)).EnsureSuccessStatusCode();
  var generation=store.WatchGeneration(_a,item)!;Assert.NotNull(generation);Assert.Null(store.WatchGeneration(_b,item));Assert.True(catalog.Cards[item].Played);
  var url=$"/PLM/v1/me/collections/{queue.Id}/playback-plan?mode=pending";var plan=await a.GetFromJsonAsync<JsonElement>(url);Assert.Equal(1,plan.GetProperty("items").GetArrayLength());Assert.Equal(0,plan.GetProperty("items")[0].GetProperty("startPositionTicks").GetInt64());
  store.WatchProgress(_a,item,generation,50000000);plan=await a.GetFromJsonAsync<JsonElement>(url);Assert.Equal(50000000,plan.GetProperty("items")[0].GetProperty("startPositionTicks").GetInt64());
  store.CompleteWatch(_a,item,generation);Assert.False(store.WatchPending(_a,item));
  (await a.PostAsJsonAsync("/PLM/v1/me/watch-later/enqueue",body)).EnsureSuccessStatusCode();Assert.False(store.WatchPending(_a,item));Assert.Single(store.Get(_a,queue.Id).Items);
  plan=await a.GetFromJsonAsync<JsonElement>(url);Assert.Empty(plan.GetProperty("items").EnumerateArray());
  queue=store.Get(_a,queue.Id).Collection;(await a.PostAsJsonAsync("/PLM/v1/me/watch-later/enqueue",new{revision=queue.Revision,itemIds=new[]{item},operationId=Guid.NewGuid()})).EnsureSuccessStatusCode();
  store.CompleteWatch(_a,item,generation);Assert.True(store.WatchPending(_a,item));Assert.True(catalog.Cards[item].Played);
  Assert.Equal(HttpStatusCode.NotFound,(await b.GetAsync(url)).StatusCode);
 }
 [Fact]public async Task QueueRejectsInvalidBatchWithoutPartialWrites(){
  using var a=Client(_a);var store=_host.Services.GetRequiredService<LibraryStore>();var catalog=(FixtureCatalog)_host.Services.GetRequiredService<ICatalogAccess>();var queue=store.Create(_a,"queue",true);var valid=Guid.NewGuid();var bad=Guid.NewGuid();catalog.Unavailable.Add(bad);
  Assert.Equal(HttpStatusCode.BadRequest,(await a.PostAsJsonAsync("/PLM/v1/me/watch-later/enqueue",new{revision=queue.Revision,itemIds=new[]{valid,bad},operationId=Guid.NewGuid()})).StatusCode);Assert.Empty(store.Get(_a,queue.Id).Items);Assert.Null(store.WatchPending(_a,valid));
 }
 [Fact]public async Task SeriesRewatchCompletesEpisodesIndependentlyAndNewEpisodesStayEligible(){
  using var a=Client(_a);var store=_host.Services.GetRequiredService<LibraryStore>();var catalog=(FixtureCatalog)_host.Services.GetRequiredService<ICatalogAccess>();var series=Guid.NewGuid();var first=Guid.NewGuid();var second=Guid.NewGuid();var third=Guid.NewGuid();
  catalog.Cards[series]=new(series,"catalogued","Series","Series",[],true,0);catalog.Cards[first]=new(first,"catalogued","First","Episode",[],true,0);catalog.Cards[second]=new(second,"catalogued","Second","Episode",[],true,0);catalog.EpisodeGroups[series]=[first,second];var queue=store.Create(_a,"queue",true);
  (await a.PostAsJsonAsync("/PLM/v1/me/watch-later/enqueue",new{revision=queue.Revision,itemIds=new[]{series},operationId=Guid.NewGuid()})).EnsureSuccessStatusCode();
  store.CompleteWatch(_a,first,store.WatchGeneration(_a,first)!);catalog.Cards[third]=new(third,"catalogued","Third","Episode",[],false,0);catalog.EpisodeGroups[series]=[first,second,third];
  var plan=await a.GetFromJsonAsync<JsonElement>($"/PLM/v1/me/collections/{queue.Id}/playback-plan?mode=pending");Assert.Equal(new[]{second,third},plan.GetProperty("items").EnumerateArray().Select(i=>i.GetProperty("itemId").GetGuid()));Assert.Single(store.Get(_a,queue.Id).Items);
 }

 [Fact]public async Task LegacyClockKeepsSavedContractAndWatchListAddChecksRevision(){
  using var a=Client(_a);var store=_host.Services.GetRequiredService<LibraryStore>();var item=Guid.NewGuid();var queue=store.Create(_a,"queue",true);
  var result=await a.PutAsJsonAsync($"/PLM/v1/me/watch-later/items/{item}?groupVersions=true",new{saved=true});result.EnsureSuccessStatusCode();var json=await result.Content.ReadFromJsonAsync<JsonElement>();Assert.True(json.GetProperty("saved").GetBoolean());Assert.True(store.WatchPending(_a,item));
  Assert.Equal(HttpStatusCode.Conflict,(await a.PostAsJsonAsync($"/PLM/v1/me/collections/{queue.Id}/items",new{revision=0,itemId=Guid.NewGuid()})).StatusCode);
  var added=Guid.NewGuid();queue=store.Get(_a,queue.Id).Collection;(await a.PostAsJsonAsync($"/PLM/v1/me/collections/{queue.Id}/items/batch",new{revision=queue.Revision,itemIds=new[]{added}})).EnsureSuccessStatusCode();Assert.True(store.WatchPending(_a,added));
 }

}
