using Jellyfin.Plugin.Plm;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Http;
using Xunit;
namespace Plm.Api.Tests;
public sealed class ProgressValidationTests
{
 private ProgressController Controller()=>new(null!){ControllerContext=new(){HttpContext=new DefaultHttpContext()}};
 [Fact]public void InvalidBatchesAndPagesAreRejectedBeforeCatalogAccess(){Assert.IsType<BadRequestResult>(Controller().Get("bad"));Assert.IsType<BadRequestResult>(Controller().Get(string.Join(',',Enumerable.Repeat(Guid.NewGuid(),201))));Assert.IsType<BadRequestResult>(Controller().Episodes(Guid.NewGuid(),-1,20));Assert.IsType<BadRequestResult>(Controller().Episodes(Guid.NewGuid(),0,21));}
 [Fact]public void ProgressRequiresAnAuthenticatedOwner(){Assert.IsType<UnauthorizedResult>(Controller().Get(Guid.NewGuid().ToString()));Assert.IsType<UnauthorizedResult>(Controller().Episodes(Guid.NewGuid()));}
}
