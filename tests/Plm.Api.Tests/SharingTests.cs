using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Plm.Core;
using Xunit;
namespace Plm.Api.Tests;
public sealed partial class HttpPrivacyTests
{
 [Fact]public async Task PublicationFollowRenameRevokeDeleteRestoreAndUnfollow(){
  using var a=Client(_a);using var b=Client(_b);var id=await Create(a);var store=_host.Services.GetRequiredService<LibraryStore>();var own=$"/PLM/v1/me/collections/{id}";var shared=$"/PLM/v1/me/shared/collections/{id}";var follow=$"/PLM/v1/me/shared/following/{id}";
  Assert.Equal(HttpStatusCode.NotFound,(await b.GetAsync(shared)).StatusCode);Assert.Empty(store.Explore("",0,20));
  (await a.PutAsJsonAsync(own+"/publication",new{revision=0,published=true})).EnsureSuccessStatusCode();
  (await b.PutAsJsonAsync(follow,new{})).EnsureSuccessStatusCode();(await b.PutAsJsonAsync(follow,new{})).EnsureSuccessStatusCode();Assert.Single(store.Followed(_b));
  store.Rename(_a,id,"Renamed",1);var view=await b.GetFromJsonAsync<JsonElement>(shared);Assert.Equal("Renamed",view.GetProperty("collection").GetProperty("name").GetString());Assert.False(view.GetProperty("collection").GetProperty("canEdit").GetBoolean());
  Assert.Equal(HttpStatusCode.NotFound,(await b.PutAsJsonAsync(own,new{revision=2,name="Attack"})).StatusCode);
  (await a.PutAsJsonAsync(own+"/publication",new{revision=2,published=false})).EnsureSuccessStatusCode();Assert.Equal(HttpStatusCode.NotFound,(await b.GetAsync(shared)).StatusCode);Assert.Equal(HttpStatusCode.NotFound,(await b.GetAsync(shared+"/thumbnail")).StatusCode);Assert.Equal(HttpStatusCode.NotFound,(await b.GetAsync(shared+"/playback-plan")).StatusCode);
  var unavailable=await b.GetFromJsonAsync<JsonElement>("/PLM/v1/me/shared/following");Assert.False(unavailable[0].GetProperty("available").GetBoolean());Assert.False(unavailable[0].TryGetProperty("list",out _));
  store.Publish(_a,id,3,true);store.SetDeleted(_a,id,4,true);Assert.Throws<CollectionMissingException>(()=>store.Published(id));store.SetDeleted(_a,id,5,false);Assert.Throws<CollectionMissingException>(()=>store.Published(id));store.Publish(_a,id,6,true);
  (await b.GetAsync(shared)).EnsureSuccessStatusCode();store.SetDeleted(_a,id,7,true);store.Cleanup(DateTimeOffset.UtcNow.AddDays(90));Assert.Single(store.Followed(_b));Assert.Equal(HttpStatusCode.NotFound,(await b.GetAsync(shared)).StatusCode);(await b.DeleteAsync(follow)).EnsureSuccessStatusCode();Assert.Empty(store.Followed(_b));
 }
 [Fact]public async Task SharedCatalogFiltersHiddenItemsAndUsesVisitorProgress(){
  using var a=Client(_a);using var b=Client(_b);var id=await Create(a);var store=_host.Services.GetRequiredService<LibraryStore>();var catalog=(FixtureCatalog)_host.Services.GetRequiredService<Jellyfin.Plugin.Plm.ICatalogAccess>();var hidden=Guid.NewGuid();var partial=Guid.NewGuid();store.AddMany(_a,id,[hidden,partial],0);store.Publish(_a,id,1,true);
  catalog.Unavailable.Add(hidden);catalog.Cards[partial]=new(partial,"catalogued","Partial","Movie",[],false,900000000);
  var shared=$"/PLM/v1/me/shared/collections/{id}";var page=await b.GetFromJsonAsync<JsonElement>(shared);Assert.Equal(1,page.GetProperty("totalRecordCount").GetInt32());var queue=await b.GetFromJsonAsync<JsonElement>(shared+"/playback-plan?mode=pending");Assert.Equal(900000000,queue.GetProperty("items")[0].GetProperty("startPositionTicks").GetInt64());
  using var anon=Client();Assert.Equal(HttpStatusCode.Unauthorized,(await anon.GetAsync(shared)).StatusCode);Assert.Empty(catalog.Favorites);
 }
}
