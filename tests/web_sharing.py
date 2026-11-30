"""Sharing UI updates, revocation and reconnection with synthetic data."""
from web_fixture import *
with sync_playwright()as p:
 browser=p.chromium.launch(**({'channel':os.environ['PLM_BROWSER_CHANNEL']}if os.environ.get('PLM_BROWSER_CHANNEL')else{}),headless=True)
 page=browser.new_page(viewport={'width':390,'height':844});page.route('http://plm-fixture.test/**',handle)
 page.add_init_script("""document.addEventListener('DOMContentLoaded',()=>{const api=ApiClient.ajax;window.sharedFixture={name:'Public list',revision:0,available:true,following:false};ApiClient.ajax=async r=>{
 const path=new URL(r.url).pathname,s=sharedFixture,c={id:'33333333333333333333333333333333',name:s.name,revision:s.revision,author:'Author',canEdit:false,isFollowing:s.following};
 if(path.endsWith('/shared/following'))return s.following?[s.available?{id:c.id,available:true,list:c}:{id:c.id,available:false}]:[];
 if(path.includes('/shared/following/')){s.following=r.type==='PUT';return {following:s.following};}
 if(path.includes('/shared/collections/')){if(!s.available)throw {status:404};if(path.endsWith('/thumbnail'))return {version:'0',dataUrl:null};return {collection:c,totalRecordCount:1,items:[{itemId:'aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa',media:{status:'catalogued',name:'Film',kind:'Movie'}}]};}
 return api(r);};},{once:true});""")
 page.goto('http://plm-fixture.test/web/#/userpluginsettings.html?pageUrl=%2FPLM%2Fweb%2Fcollections.html&sharedList=33333333333333333333333333333333')
 page.get_by_role('heading',name='Public list',exact=True).wait_for();assert not page.locator('.plm-layout').is_visible()
 page.get_by_role('button',name='Adicionar aos Favoritos',exact=True).click();page.locator('.plm-sharing-screen').get_by_role('button',name='Deixar de seguir',exact=True).wait_for()
 page.evaluate("sharedFixture.name='Renamed list';sharedFixture.revision++;document.activeElement?.blur();window.dispatchEvent(new Event('focus'))")
 page.get_by_role('heading',name='Renamed list',exact=True).wait_for();assert not page.evaluate('fixture.favorite')
 page.evaluate("sharedFixture.available=false;window.dispatchEvent(new Event('focus'))");page.get_by_role('heading',name='Lista indisponível',exact=True).wait_for();assert page.locator('.plm-sharing-screen .plm-card').count()==0
 page.evaluate("sharedFixture.available=true;sharedFixture.revision++;window.dispatchEvent(new Event('focus'))");page.get_by_role('heading',name='Renamed list',exact=True).wait_for()
 assert page.evaluate('document.documentElement.scrollWidth<=innerWidth+1')
 browser.close()
print('PASS: shared read-only view, follow, rename, revoke, restore, no implicit likes and mobile')
