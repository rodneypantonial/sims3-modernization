// Repin the queues to one final build set (runbook section 3):
//   node tools/harness/final-repin-1231.js <repo root> <tag ending -ea169> [--dry-run]
//   node tools/harness/final-repin-1231.js <repo root> --self-check   (every job of the release table is repinned or kept)
// A real run checks everything first and writes nothing on any error.
import fs from 'node:fs';
const argv=process.argv.slice(2),flags=argv.filter(a=>a.startsWith('--')),[root,argTag]=argv.filter(a=>!a.startsWith('--'));
const self=flags.includes('--self-check'),dry=self||flags.includes('--dry-run'),tag=self?'selfcheck-ea169':argTag;
if(!root||!tag||!tag.endsWith('-ea169')||flags.some(f=>f!=='--dry-run'&&f!=='--self-check'))throw'usage: <repo root> <tag ending -ea169> [--dry-run] | <repo root> --self-check';
const GATE='fold/clouding-final-1231'; // edit if the gate runs on another branch
const Q=['spawnclear-proof-merged1-1230-ea','pair-mismatch-1230-ea','release-1-matrix-ea','release-2-famswitch-ea','release-3-lotrepair-ea','release-4-saveown-ea','release-5-misc-ea','release-resortstaff-ea','release-0-trip-smoke-rerun4-1230-ea','clouding-on-proof-1230-ea','grave-save-1231-ea','reload-world-1229-ea','lot-page-copy-1228-ea169','lot-repair-page-1228-ea169','recloud-walk-stale-forced-1231-ea','epvenue-second-newgame-1231-ea','proof-errortrap-1231-ea','proof-firedamp-1231-ea','proof-fireparty-1231-ea','proof-npccancel-1231-ea','proof-shopstock-1231-ea','proof-j3-1231-ea','proof-j4-clouding-1231-ea','proof-j5-1231-ea','proof-j6-1231-ea','homewake-force-1231-ea169','homes-at-load-1231-ea','farwake-1231-ea','rabbithole-cloud-1231-ea','rabbithole-gaps-0101-ea','rabbithole-resort-1231-ea','proof-j2-1231-ea','release-route-sample-1231-ea','release-proof-three-1231-ea','slcancel-leftover-1230-ea','resort-guests-1231-ea','visit-home-rerun1-1231-ea','clouding-off-l1-rerun1-1231-ea','cloud-step-stall-smoke-1231-ea','clouded-frozen-requeue-contract-r7-0101','clouding-savematrix-frozen-requeue-quiet-town-1231','recloud-gap-detach-1231-ea','npc-trip-0101-ea','proof-stone-1231-ea','npc-visitor-service-0101-ea','proof-routetied-cancel-0101-ea','clouding-recskip-gates-rerun1-1224','clouding-several-switch-0101-ea','clouding-edit-town-0101-ea'];
// "repin": false stops repin.ts and build registration; these are repinned here on purpose (their branches are in the final build).
const REPIN_ANYWAY=['slcancel-leftover-1230-ea','clouding-recskip-gates-rerun1-1224'];
const KEEP_QUEUES={'release-4b-saveown-control-ea':'control on old pins, never repin',
  'homewake-matrix-1231-ea':'off the candidate branch, restore before the release'};
const keepPin=(queue,key,value)=>
  queue.startsWith('pair-mismatch')&&(key==='asi'||key==='iniBase')?'mixed pair on purpose':null;
// Version read-backs of earlier builds that the listed queues require. noMatch versions (copyfirst1227, rc1219m/n, int1212e) stay.
const OLD=['0.36.377-v037into','0.36.381-clfinal1231b','0.36.379-clrel1228','0.36.379-rcm1230','0.36.376-lotrepair1228','OPEN'];
const KINDS={asi:'ts3native.asi',iniBase:'ts3native.ini',fixesPackage:'ts3fixes.package',agentPackage:'ts3agent.package'};
const homewake=tag.replace(/-ea169$/,'-homewake-ea169');
const HAND=['release-4b-saveown-control-ea: keep pins, add "gateWaived": "control on old pins, never release evidence"'];
const errors=[],warnings=[],notReady=m=>(dry?warnings:errors).push(m);
const read=f=>fs.readFileSync(root+'/'+f,'utf8'),qfile=n=>'tools/harness/queues/'+n+'.json';

const rows=self?[]:JSON.parse(read('docs/data/builds.json'));
const builds=rows.builds||rows,row=name=>builds.find(b=>b.name===name);
if(!self){
  for(const name of [...Object.values(KINDS).map(k=>k+'.'+tag),'ts3fixes.package.'+homewake])if(!row(name))notReady('no builds.json row '+name);
  const keys=text=>{let section='';const out=new Set();for(const line of text.split(/\r?\n/)){let m;if(m=line.match(/^\s*\[([^\]]+)\]/))section=m[1];else if(m=line.match(/^\s*([^;#=\s][^=]*?)\s*=/))out.add(section+'.'+m[1])}return out};
  const ini='game-copy/ts3native.ini.'+tag;
  if(!fs.existsSync(root+'/'+ini))notReady('no file '+ini+': ini keys not checked');
  else{const have=keys(read(ini)),missing=[...keys(read('native/ts3native/ts3native.ini'))].filter(k=>!have.has(k));
    if(missing.length)errors.push(ini+' lacks shipped keys: '+missing.join(', '))}
}
const ver=row('ts3native.asi.'+tag)?.version||'0.0.0-DRYRUN',esc=v=>v.replace(/\./g,'\\\\.'); // esc: regex dot as JSON text
const cls=v=>v.replace(/\./g,'[.]'); // the other regex form: 0[.]36[.]377-v037into
const setVersion=(text,to)=>OLD.reduce((s,old)=>[v=>v,esc,cls].reduce((x,f)=>x.split('ts3native '+f(old)+' ').join('ts3native '+f(to)+' '),s),text);
const keepsOld=(re,to)=>{const plain=re.replace(/\\/g,'').replace(/\[\.\]/g,'.');return /ts3native (?:OPEN|0\.\d)/.test(plain)&&!plain.includes('ts3native '+to)};

// one entry per pin holder: the queue itself and each job
const holders=j=>[['(queue)',j],...j.jobs.map(x=>[x.id||x.name,x])];
const plan={};
for(const n of Q){
  if(!fs.existsSync(root+'/'+qfile(n))){notReady('missing queue file '+n);continue}
  const before=read(qfile(n));
  let t=before.replace(/("(asi|iniBase|fixesPackage|agentPackage)"\s*:\s*")(OPEN|game-copy\/ts3(?:native\.asi|native\.ini|fixes\.package|agent\.package)\.[^"]+)"/g,
    (m,head,key,value)=>keepPin(n,key,value)?m:head+'game-copy/'+KINDS[key]+'.'+(n.startsWith('homewake-matrix')&&key==='fixesPackage'?homewake:tag)+'"');
  t=t.replace(/("pinReason"\s*:\s*)("(?:[^"\\]|\\.)*")/g,(m,head,s)=>/OPEN|placeholder|repin before the run/.test(s)?head+JSON.stringify('final set '+tag+(n.startsWith('homewake-matrix')?' (fixes '+homewake+', kUnloadDesimHomeWake on)':'')):m);
  if(!n.startsWith('pair-mismatch')) // its version line is the old asi's
    t=t.split(/("noMatch"\s*:\s*\[(?:[^\]"]|"(?:[^"\\]|\\.)*")*\])/).map((part,i)=>i%2?part: // odd parts: noMatch lists, kept
      setVersion(part,ver)).join('');
  t=t.replace(/("gateBranch"\s*:\s*")[^"]+"/g,'$1'+GATE+'"');
  const j=JSON.parse(t);
  if(j.repin===false&&!REPIN_ANYWAY.includes(n))errors.push(n+': "repin": false, not listed in REPIN_ANYWAY');
  for(const [re,c] of Object.entries(j.regexCases||{})){
    for(const s of c.match||[])if(!new RegExp(re).test(s))errors.push(n+': regexCases '+re+' no longer matches '+s);
    for(const s of c.noMatch||[])if(new RegExp(re).test(s))errors.push(n+': regexCases '+re+' now matches noMatch '+s);
  }
  if(!n.startsWith('pair-mismatch'))for(const [id,o] of holders(j))for(const re in o.logRequire||{})
    if(keepsOld(re,ver))errors.push(n+' '+id+': logRequire keeps an old version: '+re);
  plan[n]={before:JSON.parse(before),after:j,text:t};
}

if(self){
  // all three written forms of a version are replaced; one that OLD does not know is refused in each form
  const forms=v=>[v,esc(v),cls(v)].map(x=>'"^ts3native '+x+' "').join();
  if(setVersion(forms(OLD[0]),'9.8.7-new')!==forms('9.8.7-new'))errors.push('setVersion leaves an old version: '+setVersion(forms(OLD[0]),'9.8.7-new'));
  for(const re of JSON.parse('['+forms('0.36.1-unknown')+']'))if(!keepsOld(re,'9.8.7-new'))errors.push('old version not refused: '+re);
  for(const re of JSON.parse('['+forms('9.8.7-new')+']'))if(keepsOld(re,'9.8.7-new'))errors.push('new version refused: '+re);
  const table=read('docs/handoff/release-queue-state-1231.md').matchAll(/^\| ([a-z0-9-]+) \| (.*?<?[^|]*) \|/gm);
  let jobs=0;
  for(const [,n,cell] of table){
    if(n==='queue')continue;
    for(const id of cell.split('<br>').map(s=>s.split(' ')[0])){
      jobs++;
      if(KEEP_QUEUES[n])continue;
      const p=plan[n],job=p&&holders(p.after).find(h=>h[0]===id)?.[1];
      if(!job){errors.push(n+' '+id+': neither repinned nor in the keep list');continue}
      for(const key in KINDS){const v=job[key]??p.after[key];
        if((v==='OPEN'||v?.startsWith('game-copy/'))&&!v.endsWith('.'+tag)&&!v.endsWith('.'+homewake)&&!keepPin(n,key,v))errors.push(n+' '+id+': '+key+' not repinned: '+v)}
    }
  }
  if(!jobs)errors.push('no jobs read from the release table');
  for(const [n,p] of Object.entries(plan))for(const [id,job] of holders(p.after))for(const key in KINDS) // also jobs added after the table
    if(/OPEN/.test(job[key]||'')&&!keepPin(n,key,job[key]))errors.push(n+' '+id+': '+key+' left OPEN');
  console.log(errors.length?errors.join('\n'):'ok '+jobs+' table jobs repinned or kept');
  process.exit(errors.length?1:0);
}

const short=v=>String(v).replace('game-copy/','');
for(const [n,p] of Object.entries(plan)){
  console.log('== '+n+(p.before.gateBranch!==p.after.gateBranch?'  gateBranch '+p.before.gateBranch+' -> '+p.after.gateBranch:''));
  const after=holders(p.after);
  holders(p.before).forEach(([id,o],i)=>{
    for(const key in KINDS){if(o[key]===undefined)continue;const to=after[i][1][key],why=keepPin(n,key,o[key]);
      console.log('  '+id+' '+key+': '+short(o[key])+(to!==o[key]?' -> '+short(to):'  KEPT: '+(why||(o[key].startsWith('game-copy/')?'already final':'no build pin'))))}
  });
  const lines=[...new Set(p.text.match(/(?<="\^?(?:diag: )?ts3native )[^ "]+(?= )/g)||[])];
  console.log('  version lines: '+(lines.join(', ').replace(/\\\\/g,'')||'none (no version read-back in this queue)'));
}
for(const [n,why] of Object.entries(KEEP_QUEUES))console.log('== '+n+'  KEPT (whole queue): '+why);
for(const f of fs.readdirSync(root+'/tools/harness/queues')){const n=f.replace(/\.json$/,'');
  if(f.endsWith('.json')&&!Q.includes(n)&&!KEEP_QUEUES[n]&&/clouding-final-1231|rabbithole|homewake|proof-j2/.test(read(qfile(n)).match(/"gateBranch"\s*:\s*"[^"]+/)?.[0]))console.log('NOT COVERED '+n)}
for(const h of HAND)console.log('BY HAND '+h);
for(const w of warnings)console.log('WARNING '+w);
for(const e of errors)console.log('ERROR '+e);
if(errors.length){console.log('nothing written');process.exit(1)}
if(dry)console.log('dry run: nothing written');
else{for(const [n,p] of Object.entries(plan))fs.writeFileSync(root+'/'+qfile(n),p.text);console.log('wrote '+Object.keys(plan).length+' queues')}
