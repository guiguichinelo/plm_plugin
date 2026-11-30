using Microsoft.Data.Sqlite;
namespace Plm.Core;
public sealed partial class LibraryStore
{
 private static void InitializeWatchQueue(SqliteConnection db){using var c=db.CreateCommand();c.CommandText="CREATE TABLE IF NOT EXISTS watch_intents(owner TEXT NOT NULL,item TEXT NOT NULL,generation TEXT NOT NULL,completed INTEGER NOT NULL DEFAULT 0,position INTEGER NULL,PRIMARY KEY(owner,item)); CREATE TABLE IF NOT EXISTS watch_operations(owner TEXT NOT NULL,operation TEXT NOT NULL,PRIMARY KEY(owner,operation));";c.ExecuteNonQuery();}
 public Dictionary<Guid,(bool Pending,long? Position)> WatchStates(Guid owner){using var db=Open();using var c=Command(db,null,"SELECT item,completed,position FROM watch_intents WHERE owner=$owner",("$owner",Key(owner)));using var rows=c.ExecuteReader();var result=new Dictionary<Guid,(bool,long?)>();while(rows.Read())result[Guid.Parse(rows.GetString(0))]=(!rows.GetBoolean(1),rows.IsDBNull(2)?null:rows.GetInt64(2));return result;}
 public string? WatchGeneration(Guid owner,Guid item){using var db=Open();using var c=Command(db,null,"SELECT generation FROM watch_intents WHERE owner=$owner AND item=$item AND completed=0",("$owner",Key(owner)),("$item",Key(item)));return c.ExecuteScalar() as string;}
 public bool? WatchPending(Guid owner,Guid item){using var db=Open();using var c=Command(db,null,"SELECT completed FROM watch_intents WHERE owner=$owner AND item=$item",("$owner",Key(owner)),("$item",Key(item)));var v=c.ExecuteScalar();return v is null?null:Convert.ToInt32(v)==0;}
 public long? WatchPosition(Guid owner,Guid item){using var db=Open();using var c=Command(db,null,"SELECT position FROM watch_intents WHERE owner=$owner AND item=$item AND completed=0",("$owner",Key(owner)),("$item",Key(item)));var v=c.ExecuteScalar();return v is null or DBNull?null:Convert.ToInt64(v);}
 public void WatchProgress(Guid owner,Guid item,string generation,long position){using var db=Open();using var c=Command(db,null,"UPDATE watch_intents SET position=$position WHERE owner=$owner AND item=$item AND generation=$generation AND completed=0",("$position",Math.Max(0,position)),("$owner",Key(owner)),("$item",Key(item)),("$generation",generation));c.ExecuteNonQuery();}
 public void CompleteWatch(Guid owner,Guid item,string generation){using var db=Open();using var c=Command(db,null,"UPDATE watch_intents SET completed=1 WHERE owner=$owner AND item=$item AND generation=$generation",("$owner",Key(owner)),("$item",Key(item)),("$generation",generation));c.ExecuteNonQuery();}
 public void EnqueueWatch(Guid owner,Guid collection,long revision,Guid[] items,Guid[] playable,Guid operation){
  if(items.Length is <1 or >100||operation==Guid.Empty)throw new ArgumentException();
  using var db=Open();using var tx=db.BeginTransaction();var list=Require(db,tx,owner,collection);if(!list.WatchLater)throw new ArgumentException();
  using(var check=Command(db,tx,"SELECT COUNT(*) FROM watch_operations WHERE owner=$owner AND operation=$op",("$owner",Key(owner)),("$op",Key(operation))))if(Convert.ToInt32(check.ExecuteScalar())>0)return;
  Touch(db,tx,owner,collection,revision);
  foreach(var item in items.Distinct()){using var c=Command(db,tx,"INSERT INTO selections(collection_id,item_id,position,added_at) VALUES($list,$item,COALESCE((SELECT MAX(position)+1 FROM selections WHERE collection_id=$list),0),$now) ON CONFLICT(collection_id,item_id) DO UPDATE SET deleted_at=NULL,position=CASE WHEN selections.deleted_at IS NULL AND NOT EXISTS(SELECT 1 FROM watch_intents WHERE owner=$owner AND item=$item AND completed=1) THEN selections.position ELSE excluded.position END",("$owner",Key(owner)),("$list",Key(collection)),("$item",Key(item)),("$now",Time(DateTimeOffset.UtcNow)));c.ExecuteNonQuery();}
  foreach(var item in playable.Distinct()){using var c=Command(db,tx,"INSERT INTO watch_intents(owner,item,generation,completed) VALUES($owner,$item,$op,0) ON CONFLICT(owner,item) DO UPDATE SET generation=CASE WHEN completed=1 THEN excluded.generation ELSE generation END,position=CASE WHEN completed=1 THEN NULL ELSE position END,completed=0",("$owner",Key(owner)),("$item",Key(item)),("$op",Key(operation)));c.ExecuteNonQuery();}
  using(var op=Command(db,tx,"INSERT INTO watch_operations VALUES($owner,$op)",("$owner",Key(owner)),("$op",Key(operation))))op.ExecuteNonQuery();
  tx.Commit();
 }
}
