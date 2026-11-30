"""List assembly, order, layout and per-item native playback options."""
from web_fixture import *

with sync_playwright()as p:
 browser=p.chromium.launch(**({'channel':os.environ['PLM_BROWSER_CHANNEL']}if os.environ.get('PLM_BROWSER_CHANNEL')else{}),headless=True)
 for width in [390,1440]:
  page=browser.new_page(viewport={'width':width,'height':900});errors=[];page.on('pageerror',lambda e:errors.append(str(e)));page.route('http://plm-fixture.test/**',handle)
  page.goto('http://plm-fixture.test/web/#/userpluginsettings.html?pageUrl=%2FPLM%2Fweb%2Fcollections.html');page.locator('#plm-app[data-controller]').wait_for()
  page.evaluate("""()=>{
   const id='22222222222222222222222222222222';fixture.bulk=50;fixture.lists.push({Id:id,Name:'Iron Man',Revision:0});fixture.selections[id]=[];
   const original=ApiClient.ajax;ApiClient.ajax=async r=>{const url=new URL(r.url),path=url.pathname,body=r.data?JSON.parse(r.data):null,c=fixture.lists.find(c=>c.Id===id),entries=fixture.selections[id];
    if(path.endsWith('/'+id+'/memberships'))return entries.map(e=>e.ItemId);
    if(path.endsWith('/items/batch')){for(const itemId of body.itemIds)entries.push({ItemId:itemId,DisplayItemId:itemId,Position:entries.length,Media:{Status:'catalogued',Name:'Added title',Kind:'Movie'}});c.Revision++;return {revision:c.Revision};}
    if(path.endsWith('/version-groups/move')){const index=entries.findIndex(e=>e.ItemId===body.displayItemId);const [entry]=entries.splice(index,1);entries.splice(body.targetIndex,0,entry);entries.forEach((e,i)=>e.Position=i);c.Revision++;return {revision:c.Revision};}
    if(path.endsWith('/playback-plan'))return {CollectionRevision:c.Revision,Items:entries.map((e,i)=>({ItemId:e.ItemId,StartPositionTicks:url.searchParams.get('mode')==='pending'?(i?1200000000:6000000000):0})),SkippedCount:0};
    return original(r);
   };window.playCalls=[];const manager={play:async options=>playCalls.push(options),queue(){},getItemsForPlayback(){}};window.webpackChunk={push:args=>{const req=()=>({playbackManager:manager});req.m={fixture:function(){/* _playNextAfterEnded getItemsForPlayback */}};args[2](req);}};PLM.changed();
  }""")
  page.get_by_role('button',name='Iron Man',exact=True).click();page.get_by_role('button',name='Adicionar títulos',exact=True).click();dialog=page.locator('.plm-sequence-dialog');dialog.locator('.plm-sequence-row').first.wait_for()
  dialog.locator('input[type=checkbox]').nth(0).check();dialog.locator('input[type=checkbox]').nth(1).check();dialog.get_by_role('button',name='Adicionar títulos',exact=True).click();page.wait_for_function('document.querySelectorAll(".plm-sequence-row input:disabled").length===2')
  assert dialog.is_visible();assert not page.evaluate('fixture.favorite');dialog.get_by_role('button',name='Cancelar',exact=True).click()
  page.get_by_role('button',name='Organizar sequência',exact=True).click();dialog=page.locator('.plm-sequence-dialog');before=page.evaluate('fixture.selections["22222222222222222222222222222222"][1].ItemId');dialog.locator('input[type=number]').last.fill('1');dialog.locator('input[type=number]').last.press('Tab');page.wait_for_function('id=>fixture.selections["22222222222222222222222222222222"][0].ItemId===id',arg=before);dialog.get_by_role('button',name='Cancelar',exact=True).click()
  page.get_by_role('button',name='Continuar lista',exact=True).click();page.wait_for_function('playCalls.length===1');assert page.evaluate('playCalls[0].startPositionTicks===6000000000&&playCalls[0].items[1].playOptions.startPositionTicks===1200000000')
  page.get_by_role('button',name='Reproduzir tudo',exact=True).click();page.wait_for_function('playCalls.length===2');assert page.evaluate('playCalls[1].items.every(i=>i.playOptions.startPositionTicks===0)')
  assert page.evaluate('document.documentElement.scrollWidth<=innerWidth+1');assert not errors,errors;page.close()
 browser.close()
print('PASS: paginated picker, batch add, duplicate state, manual sequence, resume every partial item, play-all reset and mobile')
