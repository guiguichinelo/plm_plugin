(() => {
 'use strict';const P=window.PLM,root=[...document.querySelectorAll('[id="plm-app"]')].reverse().find(r=>!r.dataset.controller);if(!P?.interactionsReady||!root)return;root.dataset.controller='1';P.styles();P.i18n.apply(root);
 const user=P.owner(),$=id=>root.querySelector('#plm-'+id);let selected='liked',lists=[],art=[],page=0,size=40,total=0,request=0,view='grid',searchTimer;
 let filters={genres:[],types:'',progress:'',search:'',sort:'name',descending:false,year:'',favorite:'',libraryId:''};
 const readScope=()=>new URL(location.hash.slice(1)||'/',location.origin).searchParams.get('libraryId')||'';
 filters.libraryId=readScope();root.classList.toggle('plm-library-scoped',!!filters.libraryId);
 const virtual=id=>id==='liked'||id==='saved';
 const isOverview=()=>!!readScope()&&new URL(location.hash.slice(1),location.origin).searchParams.get('mode')!=='list';
 const overviewHost=P.el('div','plm-library-overview-content'),rowsHost=P.el('div','plm-library-rows');overviewHost.hidden=true;overviewHost.append(rowsHost);root.append(overviewHost);
 function presentation(){
  const overview=isOverview(),scoped=!!readScope();root.classList.toggle('plm-scope-overview',overview);root.classList.toggle('plm-library-scoped',scoped);overviewHost.hidden=!overview;
  const media=$('media'),stage=media.parentElement;
  for(const node of [root.querySelector('.plm-browse-toolbar'),$('active-filters'),$('status')])if(overview)overviewHost.insertBefore(node,rowsHost);else stage.insertBefore(node,media);
  $('view').hidden=overview;$('page-size').closest('.plm-page-size-control').hidden=overview;root.querySelector('.plm-browse-toolbar').hidden=overview;$('active-filters').hidden=overview;
  const back=$('scope-back');if(back){back.hidden=!scoped||overview;back.replaceChildren(P.icon('chevron_left'),document.createTextNode(P.t('Favorites')));back.href=P.libraryRows.pageUrl('saved','overview');}
  $('pager').hidden=overview;
 }
 const sharingReady=P.sharing?Promise.resolve():new Promise((resolve,reject)=>{const s=document.createElement('script');s.src=P.api().getUrl('PLM/web/sharing.js')+'?v='+P.version;s.onload=resolve;s.onerror=reject;document.head.append(s);});
 const sequenceReady=P.sequence?Promise.resolve():new Promise((resolve,reject)=>{const s=document.createElement('script');s.src=P.api().getUrl('PLM/web/sequence.js')+'?v='+P.version;s.onload=resolve;s.onerror=reject;document.head.append(s);});
 function clearFilters(){filters={...filters,genres:[],types:'',progress:'',search:'',year:'',favorite:''};$('search').value='';page=0;chips();load();}
 const alive=()=>P.surface.isActive(root)&&P.owner()===user;const status=(text,error=false)=>{if(alive()){$('status').textContent=text;$('status').setAttribute('role',error?'alert':'status');}};
 selected=new URL(location.href.split('#')[1]||'/',location.origin).searchParams.get('list')||(filters.libraryId?'saved':'liked');if(!virtual(selected))filters.sort='custom';
 const safe=work=>async()=>{try{await work();}catch{status(P.t("PlmCouldnotcompletethisactionRefreshandtryagain"),true);}};
 async function create(){const name=await P.inputDialog(P.t("PlmListname"));if(!name)return;const c=await P.call('collections','POST',{name});selected=c.id;page=0;filters.sort='custom';P.changed();}
 async function removeUnavailable(item,button){
  const collection=selected;if(virtual(collection))return;button.disabled=true;
  try{
   const fresh=await P.call('collections/'+collection+'?limit=1');
   await P.call('collections/'+collection+'/items/'+encodeURIComponent(item.ItemId)+'?revision='+fresh.collection.revision,'DELETE');
   P.changed();
  }catch(e){status(e.status===409?P.t('PlmThislistchangedinanothersessionRefreshandtryagain'):P.t('PlmCouldnotcompletethisactionTryagain'),true);}
  finally{if(button.isConnected)button.disabled=false;}
 }
 function unavailableCard(item){
  const card=P.el('article','plm-card plm-unavailable-card'),art=P.el('div','plm-art');card.dataset.id=item.ItemId;art.append(P.icon('lock'));
  const actions=P.el('div','plm-card-actions'),remove=P.button('',()=>removeUnavailable(item,remove),'plm-icon-button plm-remove-unavailable');remove.title=P.t('PlmRemovefromlist');remove.setAttribute('aria-label',P.t('PlmRemovefromlist')+(item.Name?' — '+item.Name:''));remove.append(P.icon('remove_circle_outline'));actions.append(remove);art.append(actions);
  card.append(art,P.el('p','plm-card-title',item.Name||P.t('PlmContentunavailable')),P.el('p','plm-card-subtitle',P.t(item.Name?'PlmContentunavailable':'PlmYourselectionhasbeenkept')));return card;
 }
 function removed(id){if(selected===id){selected='liked';filters.sort='name';page=0;}}
 function sidebar(){
  $('lists').replaceChildren();const heading=P.el('div','plm-sidebar-head'),plus=P.button('',safe(create),'paper-icon-button-light plm-library-action');plus.id='plm-create-list';plus.title=P.t("PlmCreatealist");plus.setAttribute('aria-label',P.t("PlmCreatealist"));plus.setAttribute('aria-haspopup','dialog');plus.append(P.icon('add'));heading.append(P.el('p','plm-sidebar-label',P.t("PlmYourlibrary")),plus);$('lists').append(heading);
  const choices=[{id:'saved',name:P.t('PlmAllSaved')},{id:'liked',name:P.t("PlmLiked")},...lists];
  for(const c of choices){const row=P.el('div','plm-list-row'),b=P.button('',()=>{if(selected!==c.id){selected=c.id;page=0;filters.sort=virtual(c.id)?'name':'custom';sidebar();load();}},'plm-list-button'),glyph=P.icon(c.id==='saved'?'bookmarks':c.id==='liked'?'favorite':c.watchLater?'watch_later':'queue');b.setAttribute('aria-current',String(selected===c.id));b.append(glyph,P.el('span','',virtual(c.id)?c.name:P.name(c)));
   if(c.id==='saved'){$('lists').append(row);row.append(b);continue;}
   row.oncontextmenu=e=>P.listMenu(e,c,removed);b.onkeydown=e=>{if(e.key==='ContextMenu'||e.shiftKey&&e.key==='F10')P.listMenu(e,c,removed);};
   const more=P.button('',e=>P.listMenu(e,c,removed),'plm-icon-button plm-list-more');more.title=P.t("PlmListoptions");more.setAttribute('aria-label',P.t("PlmOptionsfor")+(c.id==='liked'?P.t("PlmLiked"):P.name(c)));more.append(P.icon('more_vert'));row.append(b,more);$('lists').append(row);
   if(art.some(a=>a.key===c.id.replaceAll('-','')))P.bindThumbnail(glyph,c.id);
  }
 }
 function chips(){
  $('active-filters').replaceChildren();for(const genre of filters.genres){const b=P.button('',()=>{filters.genres=filters.genres.filter(g=>g!==genre);page=0;chips();load();},'plm-filter-chip');b.append(P.el('span','',genre),P.icon('close'));b.setAttribute('aria-label',P.t("PlmRemovefilter")+genre);$('active-filters').append(b);}
  const active=filters.types||filters.progress||filters.year||filters.favorite!==''||filters.search||filters.genres.length;$('filters').classList.toggle('plm-filter-active',!!active);$('genres').textContent=filters.genres.length?P.t('Genres')+' ('+P.i18n.number(filters.genres.length)+')':P.t("Genres");
  if(active)$('active-filters').append(P.button(P.t("PlmClearfilters"),clearFilters,'plm-button plm-clear-filters'));
 }
 async function cover(c,items,ticket){const cell=$('list-cover');cell.replaceChildren(P.icon(selected==='saved'?'bookmarks':selected==='liked'?'favorite':c?.watchLater?'watch_later':'queue'));if(readScope()){await P.libraryRows.backdrop(readScope(),items,()=>ticket===request&&alive(),root);return;}const backdrop=items.find(i=>!i.unavailable&&P.image(i,true));P.setBackdrop(backdrop||null,root);
  const chosen=selected;if(art.some(a=>a.key===chosen.replaceAll('-',''))){const url=await P.thumbnail(chosen);if(url&&ticket===request&&alive()){const img=P.el('img');img.src=url;img.alt='';cell.replaceChildren(img);if(!backdrop)P.setBackdrop(url,root);}}
 }
 async function load(start=0,append=false){
  await Promise.all([sequenceReady,sharingReady]);P.sharing.mount(root,{getId:()=>selected,getCollection:()=>lists.find(c=>c.id===selected),alive});if(await P.sharing.display(root)){overviewHost.hidden=true;return;}P.sharing.following(root);P.sequence.mount(root,{getId:()=>selected,alive});presentation();P.sequence.refresh(root);const overview=isOverview(),ticket=++request;status(P.t("PlmLoading"));$('media').setAttribute('aria-busy','true');rowsHost.setAttribute('aria-busy','true');
  try{
   if(overview){await P.libraryRows.render({host:rowsHost,filters:{genres:[],types:'',progress:'',search:'',sort:'name',descending:false,year:'',favorite:'',libraryId:readScope()},start,append,live:()=>ticket===request&&alive()&&isOverview(),onMore:next=>load(next,true),onClear:clearFilters});if(ticket===request&&alive())status('');return;}
   const c=lists.find(l=>l.id===selected);let items=[];
   if(!virtual(selected)&&!c){selected='saved';filters.sort='name';sidebar();return load();}
   const data=await P.libraryProvider.page({owner:user,id:selected,filters:{...filters,genres:[...filters.genres]},page,size});items=data.items;total=data.total;
   if(ticket!==request||!alive())return;
   if(page>0&&page*size>=total){page=Math.max(0,Math.ceil(total/size)-1);return load();}
   $('list-title').textContent=selected==='saved'?P.t('PlmAllSaved'):selected==='liked'?P.t("PlmLiked"):P.name(c);$('list-description').textContent=selected==='saved'?P.t('PlmAllSavedDescription'):selected==='liked'?P.t("PlmContentsavedtoLiked"):c.watchLater?P.t("PlmMoviesshowsandothercontenttowatchlater"):'';$('count').textContent=P.i18n.count(total);$('media').replaceChildren();
   await cover(c,items,ticket);if(ticket!==request||!alive())return;
   if(!items.length){const active=filters.genres.length||filters.search||filters.progress||filters.types||filters.year||filters.favorite!=='';P.empty($('media'),active?P.t("PlmNocontentmatchesthesefilters"):P.t("PlmThislistisempty"),active?P.t("PlmChangeorclearthefilterstocontinue"):(virtual(selected)?P.t("PlmUsethehearttochooseLikedoralistTheclockaddsdirectlytoWatchLater"):P.t("PlmSequenceEmptyHint")));}
   else{const cards=P.container(view==='list'?'plm-list-view':'');for(const item of items)cards.append(item.unavailable?unavailableCard(item):P.card(item,{watchLater:!!c?.watchLater}));$('media').append(cards);}
   $('pager').hidden=total===0;$('previous').disabled=page===0;$('next').disabled=(page+1)*size>=total;$('page-number').textContent=P.t('PlmPageOf',P.i18n.number(page+1),P.i18n.number(Math.max(1,Math.ceil(total/size))));status('');
  }catch(e){if(ticket===request&&alive()){status(P.t("PlmCouldnotloadthislistTryrefreshingthepage"),true);if(overview){rowsHost.replaceChildren(P.button(P.t('PlmRetry'),()=>load(),'emby-button'));}}}finally{if(ticket===request&&alive()){$('media').removeAttribute('aria-busy');rowsHost.removeAttribute('aria-busy');}}
 }
 $('previous').onclick=()=>{page=Math.max(0,page-1);load();};$('next').onclick=()=>{page++;load();};$('page-size').onchange=()=>{size=Number($('page-size').value);page=0;load();};
 $('search').oninput=()=>{clearTimeout(searchTimer);searchTimer=setTimeout(()=>{filters.search=$('search').value.trim();page=0;chips();load();},350);};
 $('genres').onclick=safe(async()=>{const chosen=await P.genreDialog(filters.genres,{list:isOverview()?'saved':selected,libraryId:readScope()});if(chosen){filters.genres=chosen;page=0;chips();load();}});
 $('filters').onclick=safe(async()=>{const chosen=await P.filtersDialog(filters,selected==='liked');if(chosen){filters={...chosen,libraryId:readScope()};page=0;chips();load();}});
 $('sort').onclick=()=>{const d=P.el('dialog','plm-ui plm-dialog'),heading=P.el('h2','',P.t("Sort")),sort=P.el('select','plm-input');sort.setAttribute('aria-label',P.t("PlmSortby"));for(const [id,label]of [['custom',P.t("PlmListorder")],['name',P.t("LabelTitle")],['year',P.t("LabelYear")],['created',P.t("PlmDateaddedtothelibrary")],['premiere',P.t("PlmReleasedate")]])if(id!=='custom'||!virtual(selected))sort.append(new Option(label,id));sort.value=filters.sort;const order=P.el('select','plm-input');order.setAttribute('aria-label',P.t("PlmDirection"));order.append(new Option(P.t("Ascending"),'asc'),new Option(P.t("Descending"),'desc'));order.value=filters.descending?'desc':'asc';const footer=P.el('div','plm-dialog-footer');footer.append(P.button(P.t("ButtonCancel"),()=>d.close()),P.button(P.t('PlmApply'),()=>{filters.sort=sort.value;filters.descending=order.value==='desc';page=0;d.close();load();},'plm-button plm-primary'));d.append(heading,sort,order,footer);d.onclose=()=>d.remove();document.body.append(d);d.showModal();};
 $('view').onclick=()=>{view=view==='grid'?'list':'grid';$('view').replaceChildren(P.icon(view==='grid'?'view_list':'view_module'));$('view').setAttribute('aria-label',view==='grid'?P.t("PlmListview"):P.t("PlmGridview"));$('media').querySelector('.plm-cards')?.classList.toggle('plm-list-view',view==='list');};
 async function init(){try{presentation();if(isOverview()){lists=[];art=[];}else if(readScope()){lists=await P.call('collections');art=[];}else{await P.call('watch-later','POST');[lists,art]=await Promise.all([P.call('collections'),P.artworks()]);}if(!alive())return;if(!readScope())sidebar();chips();await load();}catch{status(P.t("PlmCouldnotloadyourlists"),true);}}
 const refresh=()=>{if(alive())init();};window.addEventListener('plm:changed',refresh);P.surface.mount(root,{enter:()=>{const scope=readScope();if(filters.libraryId!==scope){filters={genres:[],types:'',progress:'',search:'',sort:virtual(selected)?'name':'custom',descending:false,year:'',favorite:'',libraryId:scope};$('search').value='';page=0;}root.classList.toggle('plm-library-scoped',!!scope);const id=new URL(location.hash.slice(1),location.origin).searchParams.get('list')||(scope?'saved':'liked');if(id!==selected){selected=id;page=0;filters.sort=virtual(id)?'name':'custom';}P.libraryNavigation?.sync();init();},leave:()=>{request++;clearTimeout(searchTimer);},destroy:()=>window.removeEventListener('plm:changed',refresh)});
})();
