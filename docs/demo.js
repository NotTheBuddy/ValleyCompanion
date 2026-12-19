'use strict';
const initial = '.......'+'C*C.C*C'+'..*...*'+'C.C...C';
const board = document.querySelector('#board'), copy = document.querySelector('#copy');
const names = {'.':'Empty','C':'Chest','*':'Machine'};
const fromLink = () => /^#[.C*]{28}$/.test(location.hash) ? location.hash.slice(1) : initial;
let tiles = fromLink();
function render() {
  const groups = findGroups(tiles.match(/.{7}/g));
  const lines = groups.filter(g=>g.machines.length);
  const loose = groups.filter(g=>!g.machines.length).reduce((a,g)=>a+g.chests.length,0);
  const total = groups.reduce((n,g)=>n+g.chests.length,0);
  for(const [idx,btn] of [...board.children].entries()){
    const line=lines.findIndex(g=>g.tiles.includes(idx))+1;
    if(line) btn.dataset.line = line%2 ? 'odd':'2n';
    else delete btn.dataset.line;
    const type=tiles[idx];
    const desc = line ? ', machine group '+line : type==='C' ? ', shared pool':'';
    btn.setAttribute('aria-label', 'Row '+(Math.floor(idx/7)+1)+', column '+(idx%7+1)+'. '+names[type]+desc+'. Change tile.');
    btn.title=names[type]+desc;
    btn.innerHTML = type === '.' ? '' : '<svg aria-hidden="true"><use href="#'+(type==='C'?'chest':'machine')+'"/></svg>'+(line?'<span>'+line+'</span>':'');
  }
  document.querySelector('#total').textContent=lines.length+' machine group'+(lines.length===1?'':'s')+' · '+loose+' shared chest'+(loose===1?'':'s');
  document.querySelector('#explain').textContent=total ? (total-loose)+' of '+total+' chests connect to machines. Matching numbers belong together.' : 'Add a chest beside a machine to start a group.';
  copy.textContent='Copy layout link';
}
function update(map) {
  tiles=map;
  history.replaceState(null,'',location.pathname+'#'+tiles);
  render();
}
for(let i=0;i<28;i++){
  const btn=document.createElement('button');
  btn.type='button';btn.className='tile';
  btn.addEventListener('click',()=>update(tiles.slice(0,i)+({'.':'C','C':'*','*':'.'})[tiles[i]]+tiles.slice(i+1)));
  board.appendChild(btn);
}
window.addEventListener('hashchange',()=>{if (/^#[.C*]{28}$/.test(location.hash)){tiles=fromLink();render()}});
document.querySelector('#reset').addEventListener('click',()=>update(initial));
copy.addEventListener('click',async()=>{
  const url=location.origin+location.pathname+'#'+tiles;
  try {await navigator.clipboard.writeText(url);copy.textContent='Link copied';}
  catch {window.prompt('Copy your layout link',url);}
});
render();
