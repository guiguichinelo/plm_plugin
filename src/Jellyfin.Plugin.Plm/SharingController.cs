using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using MediaBrowser.Controller.Library;
using Plm.Core;
namespace Jellyfin.Plugin.Plm;
public sealed record PublicationChange(long Revision,bool Published);
public sealed partial class CollectionsController
{
 [HttpGet("collections/{id:guid}/publication")]public IActionResult Publication(Guid id)=>Handle(()=>new{Published=store.IsPublished(Owner,id)});
 [HttpPut("collections/{id:guid}/publication")]public IActionResult SetPublication(Guid id,PublicationChange body)=>Handle(()=>{store.Publish(Owner,id,body.Revision,body.Published);return new{Published=body.Published};});
}
[ApiController][Authorize][ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)][Route("PLM/v1/me/shared")]
public sealed class SharingController(LibraryStore store,ICatalogAccess catalog,IUserManager? users=null):ControllerBase
{
 Guid Viewer=>Guid.TryParse(User.FindFirst("Jellyfin-UserId")?.Value,out var id)&&id!=Guid.Empty?id:throw new UnauthorizedAccessException();
 IActionResult Handle(Func<object> work){Response.Headers.CacheControl="private, no-store";try{return Ok(work());}catch(CollectionMissingException){return NotFound();}catch(ArgumentException){return BadRequest();}catch(UnauthorizedAccessException){return Unauthorized();}}
 PublishedCollection Public(Guid id){var c=store.Published(id);if(users!=null&&users.GetUserById(c.Owner)==null)throw new CollectionMissingException();return c;}
 object Header(PublishedCollection c)=>new{c.Id,c.Name,c.Revision,Author=users?.GetUserById(c.Owner)?.Username??"",CanEdit=c.Owner==Viewer,IsFollowing=store.Followed(Viewer).Contains(c.Id)};
 [HttpGet("collections")]public IActionResult Explore(string search="",int startIndex=0,int limit=20)=>Handle(()=>{if(limit is <1 or >100)throw new ArgumentException();var rows=store.Explore(search,startIndex,limit+1).Where(c=>users==null||users.GetUserById(c.Owner)!=null).ToArray();return new{Items=rows.Take(limit).Select(Header).ToArray(),HasMore=rows.Length>limit};});
 [HttpGet("following")]public IActionResult Following()=>Handle(()=>store.Followed(Viewer).Select(id=>{try{return (object)new{Id=id,Available=true,List=Header(Public(id))};}catch(CollectionMissingException){return new{Id=id,Available=false};}}).ToArray());
 [HttpPut("following/{id:guid}")]public IActionResult Follow(Guid id)=>Handle(()=>{Public(id);store.Follow(Viewer,id,true);return new{Following=true};});
 [HttpDelete("following/{id:guid}")]public IActionResult Unfollow(Guid id)=>Handle(()=>{store.Follow(Viewer,id,false);return new{Following=false};});
 [HttpGet("collections/{id:guid}")]public IActionResult Get(Guid id,int startIndex=0,int limit=40,string? search=null,string? genres=null,string? progress=null)=>Handle(()=>{
  if(startIndex<0||limit is <1 or >200)throw new ArgumentException();var published=Public(id);var source=store.Get(published.Owner,id);var map=catalog.Displays(Viewer,source.Items.Select(s=>s.ItemId).ToArray());var ids=source.Items.OrderBy(s=>s.Position).Where(s=>map.ContainsKey(s.ItemId)).Select(s=>map[s.ItemId]).Distinct().ToArray();
  var filter=CatalogFilter.Parse(genres,null,progress,null,search,"custom",false,null,null);var matching=catalog.MatchingIds(Viewer,ids,filter).ToHashSet();var visible=ids.Where(matching.Contains).ToArray();var page=visible.Skip(startIndex).Take(limit).ToArray();var cards=catalog.ResolveMany(Viewer,page);Public(id);
  return new{Collection=Header(published),TotalRecordCount=visible.Length,Items=page.Where(cards.ContainsKey).Select(i=>new{ItemId=i,Media=cards[i]}).ToArray()};
 });
 [HttpGet("collections/{id:guid}/thumbnail")]public IActionResult Thumbnail(Guid id)=>Handle(()=>{var c=Public(id);var art=store.Artwork(c.Owner,id.ToString("N"));return new{Version=art?.Version,DataUrl=art==null?null:"data:image/jpeg;base64,"+Convert.ToBase64String(art.Jpeg)};});
 [HttpGet("collections/{id:guid}/playback-plan")]public IActionResult Playback(Guid id,string mode="all")=>Handle(()=>{if(mode is not("all"or"pending"))throw new ArgumentException();var c=Public(id);var adapter=new CollectionsController(store,catalog){ControllerContext=ControllerContext};var result=adapter.ProjectPlayback(store.Get(c.Owner,id),mode);Public(id);return result;});
}
