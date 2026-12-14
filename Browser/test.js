const check=(x,msg)=>{if(!x)throw Error(msg)};
const engine=typeof require==='function'?require('./engine'):analyze;
for(const [input,expected] of [
  ["He don't knows how to wrote english properly.","He doesn't know how to write English properly."],
  ['🙂 teh the the cat','🙂 the the cat'],
  ['We is ready.','We are ready.'],
  ['In order to go','To go'],
  ['I recieved a update.','I received an update.'],
  ['Hi,there!','Hi, there!'],
  ['https://example.com/teh teh@example.org ' + String.fromCharCode(96)+'teh'+String.fromCharCode(96),null],
  ['She has a university degree.',null],
  ['We have an idea.',null]
]){
  let out=input;
  for(const x of engine(input).reverse()){
    check(input.slice(x.start,x.end)===x.original,'offset');
    out=out.slice(0,x.start)+x.fix+out.slice(x.end);
  }
  check(out===(expected??input),out);
}
console.log('9 engine cases passed');
if(typeof document!=='undefined'){
  $('sample').click();
  const before=ed.value;
  check($('count').textContent==='6','count '+$('count').textContent);
  $('cards').children[0].children[3].children[0].click();
  check(ed.value===before.replace('We is','We are'),'accept');
  $('undo').click();check(ed.value===before,'undo');
  $('cards').children[0].children[3].children[1].click();
  check(ed.value===before&&$('count').textContent==='5','dismiss');
  $('filters').children[1].click();
  check($('cards').children.length===2,'filter');
  document.title='PASS';
  $('status').textContent='Tests passed';
}
