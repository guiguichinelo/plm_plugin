using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Jellyfin.Plugin.Plm;
using Microsoft.Extensions.DependencyInjection;
using Plm.Core;
using Xunit;
namespace Plm.Api.Tests;
public sealed partial class HttpPrivacyTests
{
 [Fact]public async Task SequenceAndPlaybackSpanPagesAndKeepGroupedVersionsTogether(){
  using var a=Client(_a);var id=await Create(a);var store=_host.Services.GetRequiredService<LibraryStore>();var catalog=(FixtureCatalog)_host.Services.GetRequiredService<ICatalogAccess>();var ids=Enumerable.Range(0,65).Select(_=>Guid.NewGuid()).ToArray();store.AddMany(_a,id,ids,0);catalog.Aliases[ids[1]]=ids[0];
  var url=$"/PLM/v1/me/collections/{id}";(await a.PostAsJsonAsync(url+"/version-groups/move",new{revision=1,displayItemId=ids[0],targetIndex=63})).EnsureSuccessStatusCode();
  var physical=store.Get(_a,id).Items.Select(i=>i.ItemId).ToArray();Assert.Equal(ids[0],physical[^2]);Assert.Equal(ids[1],physical[^1]);
  var page=await a.GetFromJsonAsync<JsonElement>(url+"?groupVersions=true&sort=custom&genres=Drama&startIndex=40&limit=40");Assert.Equal(24,page.GetProperty("items").GetArrayLength());Assert.Equal(ids[0],page.GetProperty("items")[23].GetProperty("displayItemId").GetGuid());
  var plan=await a.GetFromJsonAsync<JsonElement>(url+"/playback-plan?mode=all");Assert.Equal(64,plan.GetProperty("items").GetArrayLength());Assert.Equal(ids[0],plan.GetProperty("items")[63].GetProperty("itemId").GetGuid());
 }
 [Fact]public async Task BatchAndMovementRespectOwnershipRevisionAndVersionGroups(){
  using var a=Client(_a);using var b=Client(_b);var id=await Create(a);var items=new[]{Guid.NewGuid(),Guid.NewGuid(),Guid.NewGuid()};
  var url=$"/PLM/v1/me/collections/{id}";var store=_host.Services.GetRequiredService<LibraryStore>();var revision=store.Get(_a,id).Collection.Revision;
  Assert.Equal(HttpStatusCode.NotFound,(await b.PostAsJsonAsync(url+"/items/batch",new{revision,itemIds=items})).StatusCode);
  (await a.PostAsJsonAsync(url+"/items/batch",new{revision,itemIds=items})).EnsureSuccessStatusCode();
  Assert.Equal(HttpStatusCode.Conflict,(await a.PostAsJsonAsync(url+"/items/batch",new{revision,itemIds=items})).StatusCode);
  revision++;(await a.PostAsJsonAsync(url+"/version-groups/move",new{revision,displayItemId=items[2],targetIndex=0})).EnsureSuccessStatusCode();
  Assert.Equal(new[]{items[2],items[0],items[1]},store.Get(_a,id).Items.Select(i=>i.ItemId));
  var membership=await a.GetFromJsonAsync<Guid[]>(url+"/memberships?ids="+string.Join(',',items));Assert.Equal(3,membership!.Length);
  Assert.Equal(HttpStatusCode.NotFound,(await b.GetAsync(url+"/playback-plan")).StatusCode);
 }
 [Fact]public async Task PendingQueueExpandsSeriesDeduplicatesAndPreservesPartialProgress(){
  using var a=Client(_a);var id=await Create(a);var store=_host.Services.GetRequiredService<LibraryStore>();var catalog=(FixtureCatalog)_host.Services.GetRequiredService<ICatalogAccess>();
  var done=Guid.NewGuid();var partial=Guid.NewGuid();var series=Guid.NewGuid();var ep=Guid.NewGuid();var missing=Guid.NewGuid();
  catalog.Cards[done]=new(done,"catalogued","Done","Movie",[],true,0);catalog.Cards[partial]=new(partial,"catalogued","Partial","Movie",[],false,4500000000);catalog.Cards[series]=new(series,"catalogued","Series","Series",[]);catalog.Cards[ep]=new(ep,"catalogued","Episode","Episode",[],false,900000000);catalog.EpisodeGroups[series]=[done,ep];catalog.Unavailable.Add(missing);
  store.AddMany(_a,id,[done,partial,series,ep,missing],0);
  var url=$"/PLM/v1/me/collections/{id}/playback-plan";var plan=await a.GetFromJsonAsync<JsonElement>(url+"?mode=pending");
  var items=plan.GetProperty("items");Assert.Equal(2,items.GetArrayLength());Assert.Equal(partial,items[0].GetProperty("itemId").GetGuid());Assert.Equal(4500000000,items[0].GetProperty("startPositionTicks").GetInt64());Assert.Equal(ep,items[1].GetProperty("itemId").GetGuid());Assert.Equal(900000000,items[1].GetProperty("startPositionTicks").GetInt64());Assert.Equal(1,plan.GetProperty("skippedCount").GetInt32());
  var all=await a.GetFromJsonAsync<JsonElement>(url);Assert.Equal(3,all.GetProperty("items").GetArrayLength());Assert.All(all.GetProperty("items").EnumerateArray(),i=>Assert.Equal(0,i.GetProperty("startPositionTicks").GetInt64()));
 }
 [Fact]public async Task InvalidBatchIsAtomicAndDoesNotLikeTitles(){
  using var a=Client(_a);var id=await Create(a);var store=_host.Services.GetRequiredService<LibraryStore>();var catalog=(FixtureCatalog)_host.Services.GetRequiredService<ICatalogAccess>();var valid=Guid.NewGuid();var bad=Guid.NewGuid();catalog.Unavailable.Add(bad);
  var reply=await a.PostAsJsonAsync($"/PLM/v1/me/collections/{id}/items/batch",new{revision=0,itemIds=new[]{valid,bad}});Assert.Equal(HttpStatusCode.BadRequest,reply.StatusCode);Assert.Empty(store.Get(_a,id).Items);Assert.Equal(0,store.Get(_a,id).Collection.Revision);Assert.Empty(catalog.Favorites);
 }
}
