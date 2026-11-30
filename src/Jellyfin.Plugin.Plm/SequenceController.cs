using Microsoft.AspNetCore.Mvc;
using Plm.Core;
namespace Jellyfin.Plugin.Plm;
public sealed record QueueBatch(long Revision,Guid[] ItemIds,Guid OperationId);
public sealed record BatchAdd(long Revision,Guid[] ItemIds);
public sealed record SequenceMove(long Revision,Guid DisplayItemId,int TargetIndex);
public sealed partial class CollectionsController
{
 [HttpPost("watch-later/enqueue")]
 public IActionResult Enqueue(QueueBatch body)=>Handle(()=>EnqueueCore(body));
 private object EnqueueCore(QueueBatch body){
  if(body.ItemIds is null||body.ItemIds.Length is <1 or >100||body.ItemIds.Any(i=>i==Guid.Empty))throw new ArgumentException();
  var map=Map(body.ItemIds);var ids=body.ItemIds.Select(i=>map.TryGetValue(i,out var v)?v:throw new InvalidSelectionException("Unavailable item.")).Distinct().ToArray();var children=new List<Guid>();
  foreach(var id in ids){var card=catalog.Resolve(Owner,id);if(card.Status!="catalogued")throw new InvalidSelectionException("Unavailable item.");resilience?.Capture(Owner,id);children.AddRange(card.Kind is "Series"or"Season"?catalog.Episodes(Owner,id):[id]);}
  var list=store.Create(Owner,"Assistir mais tarde",true);store.EnqueueWatch(Owner,list.Id,body.Revision,ids,children.ToArray(),body.OperationId);return new{queued=ids.Length};
 }
 private object QueueOne(Guid item){var c=store.Create(Owner,"Assistir mais tarde",true);return EnqueueCore(new(c.Revision,[item],Guid.NewGuid()));}
 [HttpGet("collections/{id:guid}/memberships")]
 public IActionResult ListMemberships(Guid id,string ids)=>Handle(()=>{
  var list=store.Get(Owner,id);var parts=ids.Split(',',StringSplitOptions.RemoveEmptyEntries);if(parts.Length>100||parts.Any(s=>!Guid.TryParse(s,out _)))throw new ArgumentException();
  var requested=parts.Select(Guid.Parse).ToArray();var map=Map(list.Items.Select(s=>s.ItemId).Concat(requested));var saved=list.Items.Select(s=>map.GetValueOrDefault(s.ItemId,s.ItemId)).ToHashSet();return requested.Where(i=>map.ContainsKey(i)&&saved.Contains(map[i])).ToArray();
 });
 [HttpPost("collections/{id:guid}/items/batch")]
 public IActionResult AddBatch(Guid id,BatchAdd body)=>Handle(()=>{
  if(body.ItemIds is null||body.ItemIds.Length is <1 or >100||body.ItemIds.Any(i=>i==Guid.Empty)||body.ItemIds.Distinct().Count()!=body.ItemIds.Length)throw new ArgumentException();
  var list=store.Get(Owner,id);if(list.Collection.Revision!=body.Revision)throw new RevisionConflictException();
  if(list.Collection.WatchLater)return EnqueueCore(new(body.Revision,body.ItemIds,Guid.NewGuid()));
  var map=Map(list.Items.Select(s=>s.ItemId).Concat(body.ItemIds));var saved=list.Items.Select(s=>map.GetValueOrDefault(s.ItemId,s.ItemId)).ToHashSet();var add=new List<Guid>();
  foreach(var item in body.ItemIds){if(!map.TryGetValue(item,out var display)||catalog.Resolve(Owner,display).Status!="catalogued")throw new InvalidSelectionException("Unavailable item.");if(saved.Add(display))add.Add(item);}
  foreach(var item in add)resilience?.Capture(Owner,item);store.AddMany(Owner,id,add,body.Revision);return new{Revision=body.Revision+1,Added=add.Count};
 });
 [HttpPost("collections/{id:guid}/version-groups/move")]
 public IActionResult MoveGroup(Guid id,SequenceMove body)=>Handle(()=>{
  var list=store.Get(Owner,id);if(list.Collection.Revision!=body.Revision)throw new RevisionConflictException();
  var map=Map(list.Items.Select(s=>s.ItemId));var groups=list.Items.GroupBy(s=>map.GetValueOrDefault(s.ItemId,s.ItemId)).OrderBy(g=>g.Min(s=>s.Position)).Select(g=>(Id:g.Key,Items:g.OrderBy(s=>s.Position).Select(s=>s.ItemId).ToArray())).ToList();
  var index=groups.FindIndex(g=>g.Id==body.DisplayItemId);if(index<0||body.TargetIndex<0||body.TargetIndex>=groups.Count)throw new ArgumentException();
  var moving=groups[index];groups.RemoveAt(index);groups.Insert(body.TargetIndex,moving);store.Reorder(Owner,id,groups.SelectMany(g=>g.Items).ToArray(),body.Revision);return new{Revision=body.Revision+1};
 });
 [HttpGet("collections/{id:guid}/playback-plan")]
 public IActionResult PlaybackPlan(Guid id,string mode="all")=>Handle(()=>{
  if(mode is not("all"or"pending"))throw new ArgumentException();
  return ProjectPlayback(store.Get(Owner,id),mode);
 });
 internal object ProjectPlayback(CollectionDetails list,string mode){
  var map=Map(list.Items.Select(s=>s.ItemId));var ids=new List<Guid>();var selections=new Dictionary<Guid,Guid>();var seen=new HashSet<Guid>();var skipped=0;
  foreach(var group in list.Items.OrderBy(s=>s.Position).GroupBy(s=>map.GetValueOrDefault(s.ItemId,s.ItemId))){
   var card=catalog.Resolve(Owner,group.Key);var children=card.Kind is "Series"or"Season"?catalog.Episodes(Owner,group.Key):[group.Key];
   foreach(var child in children)if(seen.Add(child)){ids.Add(child);selections[child]=group.First().ItemId;}
  }
  var cards=catalog.ResolveMany(Owner,ids);var states=list.Collection.WatchLater?store.WatchStates(Owner):[];var items=new List<object>();
  foreach(var item in ids){if(!cards.TryGetValue(item,out var card)||card.Status!="catalogued"||card.Kind is not("Movie"or"Episode"or"Video"or"MusicVideo"or"Audio"or"AudioBook")){skipped++;continue;}bool? intent=states.TryGetValue(item,out var state)?state.Pending:null;if(mode=="pending"&&!(intent??!card.Played))continue;items.Add(new{ItemId=item,SelectionId=selections[item],StartPositionTicks=mode=="pending"?(intent==true?state.Position??(card.Played?0:card.PositionTicks):card.PositionTicks):0});}
  return new{CollectionRevision=list.Collection.Revision,Items=items,SkippedCount=skipped};
 }
}
