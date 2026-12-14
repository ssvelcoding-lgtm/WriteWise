(()=>{
  if(globalThis.stopWriteCraft){ globalThis.stopWriteCraft();return; }
  const host=document.createElement('div');
  host.style.cssText='all:initial;position:fixed;bottom:18px;right:18px;z-index:2147483647';
  const root=host.attachShadow({mode:'closed'});
  const style=document.createElement('style');
  style.textContent='div{background:white;color:#163e35;width:268px;box-shadow:0 3px 24px #102c2433;border:1px solid #cee2d9;border-radius:13px;font:14px/1.45 Segoe UI,sans-serif;padding:13px;overflow-wrap:anywhere}button{border:0;border-radius:6px;background:#175947;color:white;padding:6px 9px;margin:3px;cursor:pointer}span{font-size:12px;color:#476962}p{margin:8px 0}';
  const panel=document.createElement('div');root.append(style,panel);document.documentElement.append(host);
  let field,timer;
  const ignored=new Set();
  function stop(){
    clearTimeout(timer);host.remove();
    document.removeEventListener('focusin',focus,true);
    document.removeEventListener('input',change,true);
    delete globalThis.stopWriteCraft;
  }
  globalThis.stopWriteCraft=stop;
  function button(label,fn){
    const b=document.createElement('button');b.textContent=label;
    b.onmousedown=e=>e.preventDefault();b.onclick=fn;return b;
  }
  function eligible(t){
    if(!t||!t.isConnected||t.disabled||t.readOnly)return false;
    if(!(t instanceof HTMLTextAreaElement||t instanceof HTMLInputElement&&t.type==='text'||
      t.isContentEditable&&t.childElementCount===0))return false;
    return !/pass|pin\b|token|secret|one-time|otp|cvc|cvv|credit|card|cc-|security|bank|login|username/i.test(
      [t.name,t.id,t.autocomplete,t.placeholder,t.getAttribute('aria-label')].join(' '));
  }
  function focus(e){
    if(e.target===host)return;
    field=eligible(e.target)?e.target:null;ignored.clear();render();
  }
  function change(e){
    if(e.target===host)return;
    clearTimeout(timer);ignored.clear();
    field=eligible(e.target)?e.target:null;
    timer=setTimeout(render,300);
  }
  function render(){
    panel.replaceChildren(button('Stop',stop),' WriteCraft · On this page');
    const p=document.createElement('p');panel.append(p);
    const t=field;
    if(!eligible(t)){p.textContent='Focus a plain text field to check it.';return;}
    const read=()=>t.isContentEditable?t.textContent:t.value;
    const text=read();
    if(text.length>12000){p.textContent='Use a shorter draft or the desktop app.';return;}
    const list=analyze(text).filter(x=>!ignored.has(x.start));
    const x=list[0];
    if(!x){p.textContent='No matches in the quick rules.';return;}
    p.textContent=x.original+' → '+x.fix;
    const info=document.createElement('span');info.textContent=x.reason+' ('+list.length+')';
    panel.append(info,document.createElement('br'));
    panel.append(button('Accept',()=>{
      if(!eligible(t)||t!==field||read()!==text)return render();
      if(t.isContentEditable){
        if(t.childNodes.length!==1||t.firstChild.nodeType!==3)return;
        const r=document.createRange();r.setStart(t.firstChild,x.start);r.setEnd(t.firstChild,x.end);
        const sel=getSelection();sel.removeAllRanges();sel.addRange(r);
        document.execCommand('insertText',false,x.fix);
      }else{
        t.setRangeText(x.fix,x.start,x.end,'end');
        t.dispatchEvent(new Event('input',{bubbles:true}));
      }
      render();
    }),button('Dismiss',()=>{ignored.add(x.start);render();}));
  }
  document.addEventListener('focusin',focus,true);
  document.addEventListener('input',change,true);
  focus({target:document.activeElement});
})();
