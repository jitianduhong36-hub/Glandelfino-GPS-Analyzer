export function parseCsv(text){
 const rows=[];let row=[],field='',quoted=false;
 for(let i=0;i<text.length;i++){let c=text[i];if(c==='"'){if(quoted&&text[i+1]==='"'){field+='"';i++;}else quoted=!quoted;}else if(c===','&&!quoted){row.push(field);field='';}else if((c==='\n'||c==='\r')&&!quoted){if(c==='\r'&&text[i+1]==='\n')i++;row.push(field);if(row.some(x=>x.length))rows.push(row);row=[];field='';}else field+=c;}
 if(field.length||row.length){row.push(field);rows.push(row);}if(quoted)throw Error('CSVの引用符が閉じていません');if(rows[0])rows[0][0]=rows[0][0].replace(/^\uFEFF/,'');return rows;
}
export function gpst(text){if(!text)return NaN;const m=text.trim().match(/^(\d{4})[-/](\d{2})[-/](\d{2})[ T](\d{2}):(\d{2}):(\d{2})(?:\.(\d+))?$/);if(!m)return NaN;let t=Date.UTC(+m[1],+m[2]-1,+m[3],+m[4],+m[5],+m[6],+('0.'+(m[7]||'0'))*1000),d=new Date(t);if(d.getUTCFullYear()!==+m[1]||d.getUTCMonth()!==+m[2]-1||d.getUTCDate()!==+m[3]||d.getUTCHours()!==+m[4]||d.getUTCMinutes()!==+m[5]||d.getUTCSeconds()!==+m[6])return NaN;return t;}
export function stamp(t){return Number.isFinite(t)?new Date(t).toISOString().replace('T',' ').replace('Z',''):'';}
export function number(v){if(v===undefined||v===null||String(v).trim()==='')return null;let n=Number(v);return Number.isFinite(n)&&n!==-20000000000?n:null;}
export function lower(samples,t){let lo=0,hi=samples.length;while(lo<hi){let m=(lo+hi)>>>1;if(samples[m][0]<t)lo=m+1;else hi=m;}return lo;}
export function nearest(samples,t,tolerance=150,showInvalid=false){let i=lower(samples,t),a=samples[i-1],b=samples[i],r=!a?b:!b?a:t-a[0]<=b[0]-t?a:b;if(!r||Math.abs(r[0]-t)>tolerance)return null;if(r[2]===false&&!showInvalid)return null;return {t:r[0],v:r[1],good:r[2]!==false,ageMs:r[0]-t,reason:r[3]||''};}
export function insReason(error,converged,pvtMode){if(error!==0)return 'receiver_error';if(converged===null)return 'ins_orientation_unknown';if(converged!==1)return 'ins_orientation_unconverged';if(pvtMode!==undefined&&(pvtMode===null||pvtMode===0))return 'ins_position_unavailable';return '';}
const groups={accel:'加速度',gyro:'角速度',attitude:'姿勢',speed:'速度',quality:'測位品質',custom:'追加チャンネル'};
export function createSession(){return {version:1,name:'未読込',channels:{},tracks:{ppk:[],ins:[],gnss:[]},files:[],warnings:[],days:[],provenance:{}};}
export function importText(session,name,text){
 let table;if(name.toLowerCase().endsWith('.pos')){table=[['time_gpst','latitude_deg','longitude_deg','ellipsoidal_height_m','quality','satellites','sdn_m','sde_m','sdu_m','sdne_m','sdeu_m','sdun_m','age_s','ratio']];for(const line of text.split(/\r?\n/)){if(!line.trim()||line.trimStart().startsWith('%'))continue;let p=line.trim().split(/\s+/);if(p.length>=15)table.push([p[0]+' '+p[1],...p.slice(2)]);}}
 else table=parseCsv(text);
 if(table.length<1)return;let h=table[0],ix=Object.fromEntries(h.map((s,i)=>[s,i]));let timeIndex=ix.time_gpst??ix.time??ix.timestamp_gpst;
 if(timeIndex===undefined){session.warnings.push(name+': time_gpst列がないため未読込');return;}
 let n=0,badTime=0,known=false;const key=Object.keys;
 function add(id,label,unit,group,t,v,good=true,reason=''){let c=session.channels[id]??={id,label,unit,group,source:name,samples:[],originalCount:0};c.samples.push([t,v,good,reason]);c.originalCount++;}
 function fields(keys){return keys.map(k=>h.findIndex(x=>x.startsWith(k+' [')||x===k));}
 const vendorFields=fields(['Heading','Pitch','Roll','Ve','Vn','Vu','Latitude','Longitude','Height']);
 for(let ri=1;ri<table.length;ri++){let row=table[ri],t=gpst(row[timeIndex]);if(!Number.isFinite(t)){badTime++;continue;}n++;let get=k=>number(row[ix[k]]),err=ix.Error===undefined?0:get('Error'),good=err===0;
 if(ix.latitude_deg!==undefined){known=true;let lat=get('latitude_deg'),lon=get('longitude_deg');if(lat!==null&&lon!==null&&Math.abs(lat)<=90&&Math.abs(lon)<=180)session.tracks.ppk.push([t,lat,lon,get('ellipsoidal_height_m'),get('quality')]);for(let [col,label,unit] of [['quality','解品質Q',''],['satellites','衛星数','SV'],['ratio','AR Ratio',''],['age_s','補正齢','s'],['sdn_m','北方向標準偏差','m'],['sde_m','東方向標準偏差','m'],['sdu_m','高さ標準偏差','m']])if(ix[col]!==undefined)add('ppk.'+col,label,unit,'quality',t,get(col));}
 if(ix.ax_m_s2!==undefined||ix.wx_deg_s!==undefined){known=true;let acceleration=ix.ax_m_s2!==undefined,src=row[ix.source]||'default',group=acceleration?'accel':'gyro';let ok=get('sensor_saturated')!==1&&(get('sanity_check')??0)===0;for(let axis of ['x','y','z']){let col=acceleration?'a'+axis+'_m_s2':'w'+axis+'_deg_s';add(group+'.'+src+'.'+axis,axis.toUpperCase(),acceleration?'m/s²':'°/s',group,t,get(col),ok);}}
 if(ix.heading_deg!==undefined){known=true;let src=row[ix.message_source]||'attitude';let reason=src.startsWith('INS')?insReason(get('error'),get('imu_orientation_converged')):get('error')===0?'':'receiver_error';for(let [col,label] of [['heading_deg','Heading'],['pitch_deg','Pitch'],['roll_deg','Roll']])add('attitude.'+src+'.'+col,label,'°','attitude',t,get(col),reason==='',reason);}
 if(/INSNavGeod|PVTGeodetic/.test(name)&&vendorFields[6]>=0){known=true;let src=/INSNavGeod/.test(name)?'ins':'gnss';let reason=src==='ins'?insReason(err,get('IMU orientation converged'),get('PVTMode')):good?'':'receiver_error';let eligible=reason==='';let lat=number(row[vendorFields[6]]),lon=number(row[vendorFields[7]]);if(lat!==null&&lon!==null&&Math.abs(lat)<=Math.PI/2&&Math.abs(lon)<=Math.PI)session.tracks[src].push([t,lat*180/Math.PI,lon*180/Math.PI,number(row[vendorFields[8]]),eligible?1:0,reason]);
 let [ve,vn,vu]=vendorFields.slice(3,6).map(i=>number(row[i]));if(ve!==null&&vn!==null)add(src+'.speed','水平速度 ('+src.toUpperCase()+')','km/h','speed',t,Math.hypot(ve,vn)*3.6,eligible,reason);if(vu!==null)add(src+'.vertical','上下速度 ('+src.toUpperCase()+')','m/s','speed',t,vu,eligible,reason);
 for(let [i,label] of [[3,'東向き速度'],[4,'北向き速度']])if(vendorFields[i]>=0)add(src+'.v'+i,label,'m/s','speed',t,number(row[vendorFields[i]]),eligible,reason);
 }
 if(!known){for(let ci=0;ci<h.length;ci++){if(ci===timeIndex)continue;let val=number(row[ci]);if(val===null)continue;let label=h[ci],unit=label.match(/\[(.*?)\]/)?.[1]||'';add('custom.'+name+'.'+ci,label.replace(/\s*\[.*?\]/,''),unit,'custom',t,val);}}
 }
 session.files.push({name,rows:n,badTime});if(badTime)session.warnings.push(name+': 無効な時刻 '+badTime+'行を除外');
}
export function finish(session){let days=new Map();for(let c of Object.values(session.channels)){c.samples.sort((a,b)=>a[0]-b[0]);for(let s of c.samples){let d=stamp(s[0]).slice(0,10);days.set(d,(days.get(d)||0)+1);}let steps=[];for(let i=1;i<Math.min(c.samples.length,1000);i++){let dt=c.samples[i][0]-c.samples[i-1][0];if(dt>0)steps.push(dt);}steps.sort((a,b)=>a-b);c.intervalMs=steps[Math.floor(steps.length/2)]||100;}
 for(let t of Object.values(session.tracks))t.sort((a,b)=>a[0]-b[0]);session.days=[...days].map(([day,count])=>({day,count})).sort((a,b)=>a.day.localeCompare(b.day));if(session.days.length>1)session.warnings.push('複数日の記録を検出。日付を選んで比較してください。');session.groups=groups;return session;}
export function bounds(session,day,ppkOnly=false){let start=gpst(day+' 00:00:00'),end=start+86400000;let lo=Infinity,hi=-Infinity;let sources=ppkOnly?[session.tracks.ppk]:Object.values(session.channels).map(c=>c.samples);for(let arr of sources){let a=lower(arr,start),b=lower(arr,end);if(b>a){lo=Math.min(lo,arr[a][0]);hi=Math.max(hi,arr[b-1][0]);}}return Number.isFinite(lo)?[lo,Math.max(lo+1,hi)]:null;}
export function positionAt(track,t,tolerance=150){let i=lower(track,t),a=track[i-1],b=track[i],r=!a?b:!b?a:Math.abs(a[0]-t)<=Math.abs(b[0]-t)?a:b;return r&&Math.abs(r[0]-t)<=tolerance?r:null;}
