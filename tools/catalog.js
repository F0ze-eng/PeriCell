/* Optional: node tools/catalog.js regenerates the embedded offline model list. */
const fs=require('fs'),path=require('path');
process.chdir(path.join(__dirname,'..'));
const read=n=>fs.readFileSync(n+'.cs','utf8');
const models=new Map();
const id=(vid,p)=>vid+':'+String(p).replace(/^0x/,'').toUpperCase();
const add=(name,kind,ids,tip,aliases='',status='协议适配')=>{
  let k=name+'|'+kind+'|'+tip;
  let line=models.get(k)||{name,kind,ids:[],tip,aliases,status};
  line.ids=[...new Set(line.ids.concat(ids))];
  models.set(k,line);
};
let list=(p,s)=>s.split(' ').map(x=>id(p,x));
add('罗技 PRO X 2','鼠标',['046D:C54D'],'LIGHTSPEED 接收器，已实测读取电量。','Logitech superlight 2 GPW3','本机实测');
add('VGN Neon75','键盘',['3151:502F'],'USB 直连已实测。接线时固件可能一直上报满电。','','本机实测');
add('罗技 HID++ 2.0','键鼠',list('046D','C52B C532 C548 C539 C53A C53D C53F C541 C543 C545 C547 C54D C54F'),'按接口识别。包括部分 LIGHTSPEED、Unifying 和 Bolt 设备，型号需提供电量功能。','Logitech 优联 SUPERSTRIKE');
add('罗技 Unifying HID++ 1.0','键鼠',list('046D','C52B C532'),'仅在同一优联接收器返回旧协议标识时检查电量，部分设备只报告档位。','Logitech 优联');
add('Windows 蓝牙设备','通用',[],'Windows 已显示电量的蓝牙键鼠、耳机、手机等可直接尝试。','BLE Bluetooth 键盘 鼠标 耳机 小米','系统电量');
add('USB 标准 HID 电量','通用',[],'设备需通过功能报告提供 Battery Strength。','键盘 鼠标');
for(let [,p,,n,k,link] of read('Razer').matchAll(/new Model\(0x(\w+), "([^"]+)", "([^"]+)", "(\w+)", (\w+),/g))
    add('雷蛇 '+n,k=='mouse'?'鼠标':'键盘',[id('1532',p)],link=='true'?'雷蛇无线接收器':'USB 直连','Razer');
for(let [,n,k,ids] of read('Asus').matchAll(/new Model\("([^"]+)", Layout\.(\w+), \d+, ([^)]+)\)/g)) {
    let p=ids.split(/,\s*/).filter(x=>/^0x/.test(x));if(ids.split(',').length>=3 && n!='ROG Harpe II Extreme Edition 20')p.push("1ACE");
    if(n.indexOf('Harpe II')>=0)p.push("1AD0");
    add(n,/Keyboard|Falchion/.test(k)?'键盘':'鼠标',p.map(x=>id("0B05",x)),/Quarters|Carry/.test(k)?'部分型号只提供档位。':'华硕专用 HID 接口，按产品编号匹配。','ASUS 华硕');
}
for(let [,pr,n,v,pp] of read('CompX').matchAll(/Register\(Protocol\.(\w+), "([^"]+)", "(\w+)", "([^"]+)"\)/g)) {
    const k=/^(By|K87|Evision)$/.test(pr)?'键盘':'鼠标';
    let t='需匹配厂商接口和报告长度。';
    if(pr=='By')t='支持部分共用此接收器的键盘。自动查询间隔至少 5 分钟。';
    if(pr=='Evision')t='仅匹配指定设备名称。自动查询间隔至少 35 分钟。';
    if(pr=='K87')t='自动查询间隔至少 35 分钟，可手动刷新。';
    if(n=="VGN / VXE / ATK 键盘")n="VGN S99、V98 Pro、N75 PRO、VXE75、VXE V87 等";
    const pending=n.startsWith("HECATE") && /^(D011|D013|D017)$/.test(pp);
    add(n,k,list(v,pp),pending?t+' 该版本待实机确认。':t,'',pending?'待验证':'协议适配');
}
for(let [,n,r,c] of read('Rapoo').matchAll(/Pair\("([^"]+)",0x(\w+),(0x\w+|0),/g))
    add('雷柏 '+n,'鼠标',[r,c].filter(x=>x!='0').map(x=>id('24AE',x)),'仅接收设备主动上报的电量，请在鼠标活动时刷新。','Rapoo');
let e=read('Extra');
for(let [,n,pp] of e.matchAll(/SteelModel\("([^"]+)", Family\.\w+, \d+, ([^)]+)\)/g))
    add('SteelSeries '+n,'鼠标',pp.split(', ').map(x=>id('1038',x)),n.startsWith('Rival')?'仅接受两次相同的有效电量读数。':'部分型号以 5% 为一档。','赛睿');
for(let [,n,k,pp] of e.matchAll(/CorsairModel\("([^"]+)", (\w+), ([^)]+)\)/g)) {
    let codes=pp.split(', ').filter(x=>x!='-1').map(x=>id('1B1C',x));
    if(n=='Katar Pro Wireless')codes.push('1B1C:1B94');
    add("Corsair "+n,k=='true'?'键盘':'鼠标',codes,"支持部分 Bragi 设备和 SLIPSTREAM 接收器。",'海盗船');
}
add('Corsair SLIPSTREAM','键鼠',list('1B1C','1BA6 1BDC 2B00 1B7F 1B81 1B65 1B66 1B62 2B07 1B94'),'仅识别配对列表中支持的子设备。','海盗船');
let more=read("MoreKeys");
for(let [,p,n] of more.split('static byte[] Ask')[0].matchAll(/\{0x(\w+),"([^"]+)"\}/g))
    add('Keychron '+n,'鼠标',[id("3434",p)],'配对设备编号。仅匹配的接收器或部分 8K 型号的有线接口可读。');
add('Keychron Link / Ultra-Link / Link-KM','鼠标',list('3434','D026 D028 D029 D030 D031'),'需配对支持的鼠标或 Nape Pro。');
for(let [,p,n] of more.split('TgDevices =')[1].split('};')[0].matchAll(/\{0x(\w+),"([^"]+)"\}/g))
    add('DAREU '+n,parseInt(p,16)<4096?'键盘':'鼠标',[id('260D',p)],'设备或配对子设备编号，需匹配 TG / HS 固件。','达尔优');
add('DAREU 接收器','键鼠',list('260D','0037 0042 0112 0211 1131'),'需匹配配对设备和对应的功能报告。','达尔优');
const ry=read('Rongyuan');
for(let [,v,p,n] of ry.matchAll(/\{"(\w{4})(\w{4})","(VGN [^"]+)"\}/g))
    if(p!='502F')add(n,'键盘',[id(v,p)],'USB 直连，接线时显示的满电可能是固件固定值。');
add("VGN Neon75 / MonsGeek 部分型号","键盘",['3151:5038'],'2.4 GHz 接收器，须能返回在线状态。');
add("VGN Neon75 Extreme","键盘",['3151:5055'],'2.4 GHz 接收器');
add("VGN Neon75 Air","键盘",['391D:2A05'],'2.4 GHz 接收器');
add("VGN Neon75 Turbo","键盘",['391D:2A07'],'2.4 GHz 接收器');
add("VGN Dragonfly 部分型号","鼠标",list('391D','1A04 1A08 1A0E 1A13 1A25 1A2B 1A41'),'容圆接收器状态查询','蜻蜓');
let known=new Set([...models.values()].flatMap(m=>m.ids));
const ryIds=Array.from(ry.split('Receivers =')[1].split('.Split')[0].matchAll(/[0-9A-F]{8}/g),m=>m[0].slice(0,4)+':'+m[0].slice(4)).filter(p=>!known.has(p));
for(let i=0;i<ryIds.length;i+=6)add('容圆通用接收器 · '+(i/6+1),'键鼠',ryIds.slice(i,i+6),'仅匹配对应的 2.4 GHz 接收器状态报告。','Rongyuan MonsGeek Akko 黑爵 AJAZZ 腹灵 FL-ESPORTS Attack Shark');
require('./moreCatalog.cjs')(add,read,list);
const nativeAudio=new Set([...models.values()].filter(m=>m.kind=='耳机').flatMap(m=>m.ids));
for(let l of fs.readFileSync('tools/Headsets.txt','utf8').trim().split(/\r?\n/))
    if(!nativeAudio.has(l.slice(0,9).toUpperCase()))add(l.slice(10),'耳机',[l.slice(0,9).toUpperCase()],'需保留随附的 HeadsetControl 组件。','','随附组件');
add('Sony DualSense / DualSense Edge','手柄',list('054C','0CE6 0DF2'),'通过 USB 或蓝牙完整状态包获得档位估算。','索尼 PS5');
add('Sony DualShock 4','手柄',list('054C','05C4 09CC 0BA0'),'USB、蓝牙完整状态包或对应无线适配器。','索尼 PS4');
add('Xbox / XInput','手柄',[],'部分 XInput 无线手柄支持四档电量，采用电池图标。','微软 Microsoft');
let aliases={MCHOSE:'迈从',AULA:'狼蛛',Corsair:'海盗船',SteelSeries:'赛睿',Sony:'索尼',HyperX:'极度未知',DAREU:'达尔优',Dareu:'达尔优',Logitech:'罗技',Razer:'雷蛇',CHERRY:'樱桃',Jabra:'捷波朗',Lenovo:'联想',Glorious:'格罗瑞亚',VGN:'蜻蜓'};
Object.assign(aliases,{AJAZZ:'黑爵',GravaStar:'重力星球',Darmoshark:'达摩鲨',EWEADN:'前行者',Keychron:'渴创',EDIFIER:'漫步者',MOONDROP:'水月雨',IQUNIX:'铝厂',LANGTU:'狼途',MACHENIKE:'机械师',XIBERIA:'西伯利亚',Rongyuan:'容圆',ASUS:'华硕',Flydigi:'飞智',GameSir:'盖世小鸡',Betop:'北通',Shokz:'韶音'});
Object.assign(aliases,{'ATTACK SHARK':'攻鲨',Inphic:'英菲克',DELUX:'多彩',LINGBAO:'灵宝',KZZI:'珂芝',Redragon:'红龙',Valkyrie:'瓦尔基里',LEOBOG:'莱奥伯格'});
Object.assign(aliases,{HECATE:'漫步者 EDIFIER'});
let rows=Array.from(models.values(),r=> {
    for (let k in aliases) if(r.name.includes(k)) r.aliases+=' '+aliases[k];
    for (let code of r.ids) if(!/^[0-9A-F]{4}:[0-9A-F]{4}$/.test(code)) throw Error(code+' / '+r.name);
    return [r.name,r.kind,r.ids.join(' '),r.tip,[...new Set(r.aliases.trim().split(' '))].join(' '),r.status].join('\t');
});
const unique=new Set([...models.values()].flatMap(m=>m.ids));
console.log(rows.length+' model/transport entries, '+unique.size+' distinct product identifiers');
fs.writeFileSync('CatalogData.cs','// Generated by tools/catalog.js from the device tables in this project.\nnamespace PeriCell { internal static class CatalogData { public static readonly string[] Rows = {\n'+rows.map(s=>'    '+JSON.stringify(s)+',').join('\n')+'\n}; }}\n');
