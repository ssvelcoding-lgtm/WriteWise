chrome.runtime.onInstalled.addListener(()=>{
  chrome.contextMenus.removeAll(()=>chrome.contextMenus.create({
    id:"check",title:"Review selection in WriteCraft",contexts:["selection"]
  }));
});
chrome.action.onClicked.addListener(async tab=>{
  try{await chrome.scripting.executeScript({target:{tabId:tab.id},files:["engine.js","live.js"]});}
  catch{await chrome.tabs.create({url:"index.html"});}
});
chrome.contextMenus.onClicked.addListener(async info=>{
  if(info.menuItemId!=="check" || !info.selectionText) return;
  const id=crypto.randomUUID();
  await chrome.storage.session.set({[id]:info.selectionText});
  try {await chrome.tabs.create({url:"index.html#"+id});}
  catch(e){await chrome.storage.session.remove(id);throw e;}
});

