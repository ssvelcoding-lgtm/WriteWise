const $=id=>document.getElementById(id), ed=$('editor'), mirror=$('mirror');
let filter='All', ignored=new Set(), edits=[], saved='', timer;
function el(tag,text='',cls=''){
  const n=document.createElement(tag);
  n.textContent=text;n.className=cls;return n;
}
function button(label,fn,cls){
  const n=el('button',label,cls);n.onclick=fn;return n;
}
const key=x=>x.start+'|'+x.original;
ed.onscroll=()=>{mirror.scrollTop=ed.scrollTop};
function render(){
  clearTimeout(timer);
  const text=ed.value, all=analyze(text).filter(x=>!ignored.has(key(x)));
  const categories=['All',...new Set(all.map(x=>x.category))];
  if(!categories.includes(filter)) filter='All';
  $('filters').replaceChildren(...(all.length?categories:[]).map(c=>button(c,()=>{filter=c;render()},filter===c?'active':'')));
  $('count').textContent=all.length;
  $('metrics').textContent=(text.match(/\S+/g)||[]).length+' words  ·  '+text.length+' characters';
  $('status').textContent=text===saved?'Local only':'Unsaved changes';
  $('undo').disabled=!edits.length;
  const cards=$('cards');
  cards.replaceChildren();mirror.replaceChildren();
  if(!all.length) cards.append(el('p',text?'No more matches in the built-in rules.':'Type or try the sample to check spelling, grammar, punctuation and clarity. Save a copy before closing this tab.'));
  let cursor=0;
  for(const x of all){
    if(filter!=='All'&&x.category!==filter) continue;
    const mark=el('mark',x.original,x.category);
    mirror.append(text.slice(cursor,x.start),mark);
    cursor=x.end;
    const card=el('article','',x.category);
    const diff=button('',()=>{
      ed.focus();ed.setSelectionRange(x.start,x.end);
      ed.scrollTop=mark.offsetTop-ed.clientHeight/3;
    },'diff');
    diff.title='Locate in draft';
    const show=s=>s.replace(/ /g,x.category==='Punctuation'?'·':' ');
    diff.append(el('del',show(x.original)),'  →  ',el('ins',show(x.fix)));
    const actions=el('div','','actions');
    actions.append(button('Accept',()=>{
      if(text!==ed.value) return render();
      edits.push({text,ignored,filter});
      if(edits.length>25) edits.shift();
      const next=new Set();
      for(const id of ignored){
        const pos=Number(id.split('|')[0]);
        next.add(pos<x.end?id:(pos+x.fix.length-x.original.length)+id.slice(id.indexOf('|')));
      }
      ignored=next;
      ed.setRangeText(x.fix,x.start,x.end,'end');render();
    },'primary'),button('Dismiss',()=>{ignored.add(key(x));render()}));
    card.append(el('div',x.category+'  ·  '+x.title,'tag'),diff,el('p',x.reason),actions);
    cards.append(card);
  }
  mirror.append(text.slice(cursor),'\n');ed.onscroll();
}
ed.oninput=()=>{
  edits=[];ignored.clear();$('undo').disabled=true;
  mirror.replaceChildren();$('cards').replaceChildren();
  clearTimeout(timer);timer=setTimeout(render,140);
};
$('undo').onclick=()=>{
  const prev=edits.pop();if(!prev)return;
  ed.value=prev.text;ignored=prev.ignored;filter=prev.filter;render();
};
function loadDraft(text,name){
  if(ed.value!==saved&&!confirm('Replace your unsaved draft?'))return;
  ed.value=text;$('name').value=name;saved=ed.value;
  ignored.clear();edits=[];filter='All';render();
}
$('sample').onclick=()=>loadDraft("Hi team,\n\nWe is ready to share teh first draft. In order to finish the review, please send me your notes by Friday.\n\nI recieved a update from Maya this morning.She will join us tomorrow.\n\nThanks,\nAlex",'Project update');
$('open').onclick=()=>$('file').click();
$('file').onchange=async e=>{
  const f=e.target.files[0];if(!f)return;
  e.target.value='';
  try{loadDraft(await f.text(),f.name.replace(/\.txt$/i,''))}
  catch{$('status').textContent='Could not read file'}
};
$('save').onclick=()=>{
  const a=el('a');a.href=URL.createObjectURL(new Blob([ed.value],{type:'text/plain;charset=utf-8'}));
  a.download=($('name').value.trim()||'Draft')+'.txt';a.click();
  setTimeout(()=>URL.revokeObjectURL(a.href),2000);
  $('status').textContent='Download requested';
};
$('copy').onclick=async()=>{
  try{await navigator.clipboard.writeText(ed.value);$('status').textContent='Copied'}
  catch{ed.select();$('status').textContent='Press Ctrl+C to copy'}
};
window.onbeforeunload=e=>{if(ed.value!==saved){e.preventDefault();e.returnValue=true}};
render();
if(location.protocol==='chrome-extension:'&&location.hash){
  const id=location.hash.slice(1);
  chrome.storage.session.get(id).then(data=>{
    if(data[id])loadDraft(data[id],'Selection');
    chrome.storage.session.remove(id);
    history.replaceState(null,'','index.html');
  });
}
