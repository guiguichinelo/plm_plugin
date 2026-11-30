"""Watch state badge and ordered queue selection; no native history writes."""
from web_fixture import *
with sync_playwright() as p:
 browser=p.chromium.launch(headless=True)
 for width in [390,1440]:
  page=browser.new_page(viewport={'width':width,'height':900});page.route('http://plm-fixture.test/**',handle)
  page.goto('http://plm-fixture.test/web/#/userpluginsettings.html?pageUrl=%2FPLM%2Fweb%2Fcollections.html');page.locator('#plm-app[data-controller]').wait_for()
  page.evaluate("""()=>{window.queueCalls=[];const original=PLM.call;PLM.call=async(path,method,body)=>{
   if(path==='watch-later')return {id:'queue',revision:0};
   if(path==='watch-later/enqueue'){queueCalls.push(body);return {queued:body.itemIds.length};}
   if(path.startsWith('collections/source?'))return {collection:{revision:0},totalRecordCount:2,items:[{itemId:'first',media:{name:'First',played:true}},{itemId:'second',media:{name:'Second'}}]};
   return original(path,method,body);
  };const host=document.createElement('div');document.body.append(host);PLM.sequence.mountSelection(host,()=> 'source',false);
  const badge=PLM.card({Id:'watched',Name:'Watched',Type:'Movie',UserData:{Played:true}});document.body.append(badge);
  }""")
  assert page.locator('.cardIndicators > .playedIndicator .indicatorIcon.check').count()==1
  assert page.locator('.plm-card[data-id=watched] .cardImageContainer').count()==1
  page.get_by_role('button',name='Selecionar t\u00edtulos',exact=True).last.click();dialog=page.locator('.plm-sequence-dialog');dialog.locator('input[type=checkbox]').nth(1).check();dialog.locator('input[type=checkbox]').nth(0).check()
  dialog.get_by_role('button',name='Adicionar a Assistir mais tarde',exact=True).click();page.wait_for_function('queueCalls.length===1');assert page.evaluate("queueCalls[0].itemIds.join(',')==='first,second'")
  assert page.evaluate('document.documentElement.scrollWidth<=innerWidth+1');page.close()
 browser.close()
print('PASS: watched badge, ordered batch independent of click order, mobile width')
