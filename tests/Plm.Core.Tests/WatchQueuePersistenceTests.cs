using Plm.Core;
using Xunit;
namespace Plm.Core.Tests;
public sealed class WatchQueuePersistenceTests
{
 [Fact]public void InterruptedRewatchSurvivesReopenAndOldCompletionCannotFinishNewIntent(){
  var root=Path.Combine(Path.GetTempPath(),"plm-queue-"+Guid.NewGuid());Directory.CreateDirectory(root);
  try{var path=Path.Combine(root,"plm.db");var store=new LibraryStore(path);var owner=Guid.NewGuid();var item=Guid.NewGuid();var c=store.Create(owner,"queue",true);store.EnqueueWatch(owner,c.Id,0,[item],[item],Guid.NewGuid());var generation=store.WatchGeneration(owner,item)!;store.WatchProgress(owner,item,generation,123000000);
   var reopened=new LibraryStore(path);Assert.True(reopened.WatchPending(owner,item));Assert.Equal(123000000,reopened.WatchPosition(owner,item));reopened.CompleteWatch(owner,item,generation);Assert.False(reopened.WatchPending(owner,item));c=reopened.Get(owner,c.Id).Collection;reopened.EnqueueWatch(owner,c.Id,c.Revision,[item],[item],Guid.NewGuid());reopened.CompleteWatch(owner,item,generation);Assert.True(reopened.WatchPending(owner,item));Assert.Null(reopened.WatchPosition(owner,item));Assert.Single(reopened.Get(owner,c.Id).Items);
  }finally{Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();Directory.Delete(root,true);}
 }
}
