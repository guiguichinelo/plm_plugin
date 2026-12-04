"""React catalog cards delegate hearts to PLM while retaining native play/menu actions."""
from web_fixture import *
with sync_playwright() as p:
 browser=p.chromium.launch(headless=True)
 page=browser.new_page();page.route('http://plm-fixture.test/**',handle);page.goto('http://plm-fixture.test/web/#/home');page.wait_for_function('window.PLM?.interactionsReady&&PLM.i18n.loaded')
 page.evaluate("""()=>{
 fixture.lists.push({Id:'22222222222222222222222222222222',Name:'Cinema',Revision:0});window.nativeHeartClicks=0;window.otherClicks=0;
 window.addReactCard=()=>{document.querySelector('#react-test-card')?.remove();const c=document.createElement('div');c.id='react-test-card';c.className='card';c.dataset.id='aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa';c.dataset.type='Movie';c.innerHTML='<button class="cardOverlayButton itemAction" data-action="none" title="Localized favorite"><svg data-testid="FavoriteIcon"><path d="M0 0h24v24H0z"></path></svg></button><button class="cardOverlayButton itemAction" data-action="none" id="native-playstate"><svg data-testid="CheckIcon"></svg></button><button class="cardOverlayButton itemAction" data-action="menu" id="native-menu">More</button>';c.querySelector('button').onclick=()=>{nativeHeartClicks++;fixture.favorite=!fixture.favorite;};for(const b of c.querySelectorAll('button:not(:first-child)'))b.onclick=()=>otherClicks++;document.body.append(c);};addReactCard();
 }""")
 page.locator('#react-test-card svg[data-testid=FavoriteIcon] path').click();picker=page.locator('.plm-picker[open]');picker.wait_for();assert page.evaluate('nativeHeartClicks')==0;assert not page.evaluate('fixture.favorite')
 picker.get_by_role('checkbox',name='Cinema',exact=True).check();page.wait_for_function("document.querySelector('#react-test-card button').classList.contains('plm-saved-heart')");picker.get_by_role('button',name='Fechar',exact=True).click();assert not page.evaluate('fixture.favorite')
 page.evaluate('addReactCard()');heart=page.locator('#react-test-card button').first;heart.focus();heart.press('Enter');picker.wait_for();assert picker.get_by_role('checkbox',name='Cinema',exact=True).is_checked();assert page.evaluate('nativeHeartClicks')==0;picker.get_by_role('button',name='Fechar',exact=True).click()
 page.locator('#native-playstate').click();page.locator('#native-menu').click();assert page.evaluate('otherClicks')==2
 page.locator('html').evaluate("e=>e.lang='en-us'");page.wait_for_function("PLM.i18n.locale==='en-us'");heart.focus();heart.press('Space');picker.wait_for();assert page.evaluate('nativeHeartClicks')==0
 browser.close()
print('PASS: React SVG/path clicks, keyboard, rerendered cards, locale change, independent memberships and native non-heart actions')
