// Additional search labels for the actual readers under profiles and MoreProfiles.cs.
// A row is one model or shared transport, not a claim of physical verification.
module.exports=function(add,read,list) {
 const brand=name=>read('profiles/Brands/'+name);
 const rows=(kind,lines,tip='按 USB 编号、接口和报告格式匹配，需设备在线。')=>{
    for(const line of lines.trim().split(/\r?\n/)){
        let [name,keys='',note='',aliases='',status='协议适配']=line.trim().split('|');
        if(!name)continue;
        let vendor='';
        let ids=keys?keys.split(/\s+/).map(code=>{
            if(code.includes(':'))[vendor,code]=code.split(':');
            return vendor+':'+code;
        }):[];
        add(name,kind,ids,note||tip,aliases,status);
    }
 };
 const data=(kind,records,tip)=>rows(kind,records.join('\n'),tip);
 const hs=records=>data('耳机',records,'需匹配的无线接收器或 USB 状态接口。不同硬件版本可能使用不同编号。');
 hs([
 'AJAZZ AHM10 MAX||仅匹配 AHM10 MAX 的专用报告。AHW10 有线版不适用。',
 '狼蛛 AULA G9|38A6:0030|通过专用状态接口接收耳机主动上报的百分比。',
 'Sony PULSE 3D|054C:0D5E|部分固件只报告档位。支持 HeadsetControl 和接收器状态上报。',
 'HyperX Cloud Flight 2|03F0:0AC1|等待耳机上报电量，分别解析充电和连接状态。',
 'ATK N9 Pro|373B:11CB 11CA|接收器或 USB 线连接，使用设备自带的状态串口。ATK HUB 占用时请先退出。',
 'ATK N9 Ultra|373B:1204 1203|接收器或 USB 线连接，使用设备自带的状态串口。ATK HUB 占用时请先退出。',
 'ATK N9 V2 Ultimate|373B:1262 1261',
 'ATK N9 V2 Pro|373B:12D4 12D3',
 'ATK N9 V2 Ultra|373B:12D6 12D5',
 'VGN OMNISOUND|372E:10BB|在兼容的 USB 音频控制接口上读取电量。|蜻蜓',
 'EDIFIER 花再 Halo Space|2D99:E049|适用于 2.4 GHz 接收器。耳机充电时可能停止回传。|漫步者',
 'AULA A9|38A6:001D|需 AULA-A9 或 AULA-A9 PC 底座。',
 'MCHOSE V9 Pro / G9 PRO|291D:385D|匹配接收器或 USB 线的 C-Media 接口，需产品名称或接口特征符合。',
 'XIBERIA 其他无线耳机||匹配西伯利亚 36F9 下支持索引式状态报告的部分 2.4 GHz 接收器。|西伯利亚 CROCIRIS',
 'XIBERIA T7|36F9:F008|只读取耳机的电量，忽略接收器自身的固定满电值。|CROCIRIS',
 'FIFINE HT6|3142:00C3|支持 HT6 及部分 3142 下采用相同状态接口的接收器。',
 'IQUNIX ITX Pro|3869:771A 60EA|无线接收器或 USB 线。|铝厂',
 'MOONDROP GM01 Pro|35D8:0133||水月雨',
 '竹林鸟 烛龙 ZG4|3654:5055|通过 Z HUB 兼容的 2.4 GHz 接收器读取。|ZhuAudio',
 '竹林鸟 朱雀 ZG3 系列|20F8:A962 A963 A964 046A:01ED 4C4A:4255|仅支持符合 C-Media 状态接口特征的版本。|ZhuAudio',
 'DARKRIM 影弑 SHADOW|3654:6901|需匹配的 2.4 GHz 接收器。|寸渊',
 'Lenovo Wireless VoIP Headset|17EF:A07D',
 'HyperX Cloud Alpha Wireless|03F0:098D 1743 1765',
 'HyperX Cloud Alpha 2 Wireless|03F0:08BE',
 'HyperX Cloud II Wireless|03F0:0696 018B 0951:1718',
 'HyperX Cloud II Core Wireless|03F0:069F 0795 0995',
 'HyperX Cloud Stinger 2 Wireless|03F0:0D93',
 'HyperX Cloud III Wireless|03F0:05B7 0C9D 0FCC',
 'HyperX Cloud III S Wireless|03F0:02CC 06BE',
 'HyperX Cloud Flight / Flight S|0951:16C4 1723 1749 16EA 16EB 03F0:0E90',
 'HyperX Virtual Surround Sound|03F0:0B92|USB 声卡未提供电量接口。3.5 mm 连接无法传回电量。|声卡 有线|仅识别',
 'Logitech G PRO X 2 LIGHTSPEED 耳机|046D:0AF7',
 'Logitech G522 LIGHTSPEED|046D:0B18',
 'Logitech G PRO X 3 LIGHTSPEED|046D:0B45',
 'Logitech ASTRO A20 X|046D:0B35 0B2E',
 'Logitech ASTRO A50 Gen 4 / Gen 5|9886:002C 046D:0B1C|通过对应的充电底座查询。',
 'ASUS ROG Strix Go 2.4|0B05:18D6 18D7||华硕',
 'Sony INZONE H5 / H9 II / Buds|054C:0EBF 0FA8 0EC2',
 'Sony PULSE Explore|054C:0ECC 0ED0|使用 PlayStation Link 接收器或兼容充电盒接口。仅显示实际回传的分项。',
 'Jabra Link / GN USB 耳机||支持 0B0E 下符合 GN 状态报告格式的接收器或设备。',
 'Jabra Link 380|0B0E:24C7 24C8 24C9 24CA|通过 Link 接收器读取已连接的耳机。',
 'Jabra Link 390|0B0E:2E50 2E51 2E56 2E57|通过 Link 接收器读取已连接的耳机。',
 'Jabra Evolve2 65 Flex|0B0E:2517 2518 2519|匹配 GN USB 状态接口。',
 'Jabra Evolve3 75|0B0E:2546 2547 2548|匹配 GN USB 状态接口。',
 'Audeze Maxwell / Maxwell 2|3329:4B19 4B18 4B1A 4B29 4B28',
 'AKG N9 Hybrid|0ECB:20D9',
 'Skullcandy PLYR / Crusher PLYR 720|34F0:3210 5310',
 'EPOS H3PRO Hybrid / GSP 670 / GTW 270|1395:0303 0101 0089 0300 008A 0301 009E|匹配 Capricorn USB 接口。|森海塞尔 Sennheiser',
 'Corsair VOID Elite Wireless|1B1C:0A55',
 'Razer BlackShark V2 Pro / Nari|1532:0528 051C 0555 0556 0583||旋风黑鲨',
 'Razer BlackShark V3 X HyperSpeed|1532:057D 0A5B 1021|匹配 PC、Xbox 或 PlayStation 版的专用接收器。|旋风黑鲨',
 'Razer BlackShark V2 HyperSpeed / Kraken V4 系列|1532:0565 056E 056C 0568 0567||北海巨妖 旋风黑鲨',
 'Razer Barracuda Pro|1532:053A||梭鱼',
 'Razer Kraken Kitty V3 Pro|1532:0587 0588||北海巨妖 萌猫版',
 'SteelSeries Arctis GameBuds|1038:230A 2317|匹配专用无线接收器，分项电量取决于固件返回内容。|赛睿',
 'SteelSeries Arctis 1 / 7X / 7P|1038:12B3 12B6 12D7 12D5||寒冰',
 'SteelSeries Arctis 7 / 7+ / 9 / Pro Wireless|1038:1260 1252 12AD 12C2 12C4 220E 2212 2216 2236 1290||寒冰',
 'SteelSeries Arctis Nova 3 / 5 无线系列|1038:2269 226D 2232 2253',
 'SteelSeries Arctis Nova 7 / 7X / 7P|1038:22A1 227E 2258 229E 22AD 22A9 22A5 22A7 2298 2202 2206 223A 227A 22A4 220A|部分版本只报告电量档位。',
 'SteelSeries Arctis Nova Pro / Elite / Pro Omni|1038:12E0 12E5 2244 2290'
 ]);
 for(const [,pid,name] of read('MoreProfiles').matchAll(/\{0x(\w{4}),"(MCHOSE [^"]+)"\}/g))
    add(name,name.includes('K20')?'音箱':'耳机',['3837:'+pid],'使用匹配的 USB 接收器或控制接口，按固件返回的状态区分充电和休眠。');
 for(const [,name,dongle,cable] of brand('RazerBlackSharkV3').matchAll(/new\("(Razer [^"]+)", 0x(\w+), 0x(\w+)\)/g))
    add(name,'耳机',list('1532',dongle+' '+cable),'匹配对应平台的专用接收器或 USB 线。','旋风黑鲨');
 const bluetooth='蓝牙连接后，开启「耳机分耳电量」。能否显示左右耳及充电盒取决于型号、固件和蓝牙服务。';
 data('耳机',[
  '华为 FreeBuds Pro 系列||匹配 Pro、Pro 2、Pro 3、Pro 4 和 Pro 5。需保留原始蓝牙型号名。|Huawei FreeBudsPro FreeBudsPro2 FreeBudsPro3 FreeBudsPro4 FreeBudsPro5 华为FreeBudsPro2 华为FreeBudsPro3 华为FreeBudsPro4 华为FreeBudsPro5',
  '华为 FreeBuds 数字系列及 SE||匹配 3、3i、4E、4i、5、6、6i、7、7i 和部分 SE 型号。需耳机提供兼容服务。|Huawei FreeBuds3 FreeBuds3i FreeBuds4E FreeBuds4i FreeBuds5 FreeBuds6 FreeBuds6i FreeBuds7 FreeBuds7i FreeBudsSE FreeBudsSE2 FreeBudsSE4 FreeBudsSE4ANC',
  '华为 FreeBuds 5i||为避免影响连接，跳过华为专用查询。请查看 Windows 是否提供总电量。|Huawei|系统电量',
  '华为 FreeClip / FreeClip 2 / FreeArc||支持匹配服务的耳夹式和开放式耳机。蓝牙名称应保留型号。|Huawei 耳夹 华为FreeClip2 华为FreeArc',
  '华为 FreeBuds Studio / FreeLace Pro 系列||匹配 Studio、FreeLace Pro 和 Pro 2，使用整体电量。|Huawei FreeLacePro2',
  '荣耀 HONOR Earbuds / 亲选||匹配部分 Earbuds、Earbuds X 和亲选 X5 系列。需要耳机保留系统可识别的名称。|Earbuds2 Earbuds2SE Earbuds2Lite EarbudsSE EarbudsS2 Earbuds3Pro Earbuds3i EarbudsX3i EarbudsX3Lite EarbudsX3SE EarbudsX5 X5Pro',
  '小米 Xiaomi / Redmi Buds||通过匹配设备地址的蓝牙广播或兼容的 Fast Pair 信息读取。部分型号需开盖。|红米 AirDots FlipBuds OpenWear RedmiBuds5 RedmiBuds6Lite 小米耳机 红米耳机',
  'OPPO Enco / 一加 OnePlus Buds||需相应蓝牙服务或已核对设备地址的广播，充电盒需实际回传。|Nord Buds OnePlusBudsZ2 EncoX 一加耳机',
  'realme Buds / DIZO|||真我 BudsT100 BudsT110',
  'vivo TWS / iQOO TWS||支持部分数字系列及 Air 系列。需蓝牙名称和服务均符合。|维沃 vivoTWS1 vivoTWS2 vivoTWS3 vivoTWS3Pro vivoTWS4 vivoTWS4HiFi vivoTWS5 vivoTWS5Pro vivoTWSAir iQOOTWS1 iQOOTWS2 iQOOTWS5 iQOOTWSAir',
  'Samsung Galaxy Buds 系列|||三星 Buds2 Buds3 Buds4 FE',
  'Sony WF / WH / WI / LinkBuds||需兼容的索尼蓝牙服务。头戴式型号通常只返回整体电量。|索尼 ULT WEAR',
  'Nothing Ear / CMF Buds',
  'Google Fast Pair 兼容耳机||接收已连接耳机发布的电池消息。部分 JBL、Pixel Buds 等型号可尝试，需支持电池消息。|谷歌',
  '其他蓝牙耳机||Windows 或标准蓝牙电池服务返回百分比时可显示总电量。此条不代表支持专用分耳协议。|Apple 苹果 AirPods 漫步者 韶音 Shokz 倍思 Baseus Anker 声阔 Soundcore QCY 绿联 JBL Bose 飞利浦 魅族 Meizu 魅蓝 魅族 漫步者 雷蛇|系统电量'
 ],bluetooth);
 add('蓝牙电池服务 BLE','通用',[],'Windows 没有百分比时，尝试从已连接设备的标准电池服务读取。','Bluetooth GATT 键盘 鼠标 耳机 手柄','系统电量');
 data('键盘',[
  '雷柏 V700DIY-98 / 87 / 75|24AE:1905 4805 1906 4806 1907 4807|需设备主动上报电量，可尝试按键唤醒。|Rapoo V700DIY-87 V700DIY-75',
  '雷柏 V700DIY-98 / 75 长续航版|24AE:1924 4824 7204 6204|按控制器版本识别状态消息。|Rapoo V700DIY-75',
  '雷柏 A83 Air|24AE:1914 4814|通过专用状态接口接收上报。|Rapoo',
  '雷柏 VT68|24AE:4832|通过 G-COME 控制接口读取状态。|Rapoo',
  'ATK A87 Pro / A98 / A98 Pro / A87 Ultra|373B:111F 114E 1152 111E 114D 1151 1231|匹配 HFD 接收器或 USB 线。',
  'ATK YOGO 75 / 75 Pro|373B:1200 11FF 119C 119B|匹配 Evision V2 接口。',
  'ATK A87 Ultra / A98 Ultra / V75X Ultra / RS8 Neo|373B:1242 1244 124B 1255',
  'VGN V98 Pro V4 / V87 Pro V2 / V108 Pro|391D:2A03 2A04 2A0A 2A06 2A08||TIMI',
  'VGN V108|391D:2A02',
  'MCHOSE G98 系列|3837:1015 2025 2023|仅匹配 QHW 状态接口，自动刷新间隔至少 5 分钟。',
  'MCHOSE 无线键盘|3837:3033 200E 2015 2020 2021|需接收器提供兼容的配置读取接口。',
  'MCHOSE BY 键盘|3837:201B 41E4:2001 2004|自动查询间隔至少 5 分钟。',
  'AULA F75 Max / F108 Pro|05AC:024F|共用编号，需匹配 Sonix 专用接口。',
  'AULA NOVA87 / 部分华奋达方案键盘|0C45:FEFC|需匹配 Sonix 接口。|Huafenda 狼途 LANGTU',
  'AULA HERO 68 系列|372E:103E|部分型号只有有线连接，未配电池的版本不会显示电量。',
  'EWEADN X87|0C45:FEFE|适用于对应固件的 2.4 GHz 接收器。|前行者',
  'GANSS GS3104T / GS3104T Pro|05AC:024F|普通版与 Pro 版使用不同控制接口。|高斯',
  'Lofree Flow Lite84|05AC:024F|按控制接口和产品名筛选。|洛斐',
  'AJAZZ AK966 / AK992|320F:5088 5055 50C3',
  'AJAZZ AF82|05AC:024F|共用编号，需匹配专用状态报告。',
  'AJAZZ AK820 Max Plus|1A2C:A036',
  'LANGTU T98 RGB / T75|1A2C:A047 A071||狼途',
  'CHERRY MX 2.0S WL Pro|046A:01E0 01DE',
  'Alienware Pro Wireless|413C:211D||外星人 戴尔',
  'URX Core75 Wireless|36B0:3002',
  'WOBKEY Rainy 系列|36B0:3071 3075 3002 3091 3098||雨75 雨98 Rainy75 Rainy98',
  'WOBKEY Zen 65|36B0:3025',
  'PMO Wave75|36B0:3009',
  'PMO Aurora80|36B0:3004',
  'GravaStar Mercury K98 Pro / V75 Ultra|372E:10E5 10FE 106C 19F5:FB8E FB96 FB97 FB98',
  'NuPhy 2.4 GHz / NuPhyIO||匹配 19F5 下的部分专用控制接口。|纽斐',
  'RK Royal Kludge 无线键盘|258A:0030 0148 01BB 0233|需通过型号确认，按接收器、线缆及固件区分。|R98Pro M70 皇家键盘',
  'CAROTMAS Mars68|3151:502B|容圆接收器。',
  'MonsGeek FUN60 Pro / M2 V5 HE|3151:5026 5038|容圆接收器。多个型号共用接收器编号。',
  'FL·ESPORTS 无线接收器|38A9:0002|匹配腹灵部分三模键盘。|腹灵 FL-ESPORTS',
  '容圆无线键盘||适用于部分 MonsGeek、Akko、AJAZZ、VGN 等兼容接收器。|黑爵 Rongyuan'
 ]);
 for(const [,pid,name] of read('profiles/Dongles').split('AtkKeyboards =')[1].split('];')[0].matchAll(/\(0x(\w{4}), "([^"]+)"\)/g))
   add(name,'键盘',['373B:'+pid],'Evision 状态接口。自动查询间隔至少 35 分钟，可手动刷新。');
 const byTip='需匹配 2.4 GHz 接收器的 20 字节状态接口。按回传型号码识别，自动查询间隔至少 5 分钟。';
 for(const [,pid,name] of read('MagicDevices').matchAll(/\[0x(....)\]="([^"]+)"/g))
    add('Apple '+name,name.startsWith('Magic Keyboard')?'键盘':'鼠标',['05AC:'+pid,'004C:'+pid],
       '适用于提供专用电量报告的充电款。蓝牙或 USB 连接时，Windows 驱动需开放该状态报告。',
       '苹果 '+(name.startsWith('Magic Keyboard')?'妙控键盘':name=='Magic Trackpad'?'妙控板 触控板':'妙控鼠标'));
 for(const [,pid,name] of read('MoreMice').matchAll(/\[0x(....)\]="([^"]+)"/g))
    add(name,'鼠标',['3057:'+pid],'需匹配 VAXEE 的状态报告。电量以 5% 为一档，接收器可能使用通用名称。','VAXEE ZYGEN');
 add('BenQ ZOWIE EC-CW','鼠标',list('04A5','8005 8006'),'需使用配套接收器或 USB 线提供电量和电压数据。','明基 卓威 EC1-CW EC2-CW EC3-CW');
 add('Cooler Master MM712 / MM731','鼠标',list('2516','01B7 0169 0167'),'接收器通过回传型号码识别鼠标。','酷冷至尊');
 add('ROCCAT Kone Pro Air','鼠标',['1E7D:2C8E'],'接收器上报的两处电量一致时显示。','冰豹');
 for(const [,name] of read('SharedBoards').matchAll(/\[0x[0-9A-F]{6}\]="([^"]+)"/g)){
    const keys=['3554:FA09'];
    if(/^(MCHOSE|Redragon) /.test(name))keys.push('41E4:2001','05AC:024F');
    add(name,'键盘',keys,byTip);
 }
 add('AULA F87 Pro','键盘',['3554:FA09'],'支持接收器的电量状态报告，部分固件只显示通用键盘名称。');
 add('AULA F99 MAX','键盘',['05AC:024F'],'需产品名为 F99 MAX Dongle 且固件标识匹配的接收器。自动查询间隔至少 5 分钟。');
 add('HECATE G5M PRO Dual 8K','鼠标',['35BB:D3F9','35BB:D3F8'],'无线接收器或 USB 线。无线首次满电会再次确认。部分固件充电时仅识别供电。','双8K');
 for(const [,v,p,name] of read('WirelessKeys').matchAll(/\[\(0x(....),0x(....)\)\]="([^"]+)"/g))
    add(name,'鼠标',[v+':'+p],'需匹配 64 字节 Evision 接口，该硬件版本待实机确认。','','待验证');
 for(const name of ['iLovBee B75','Valkyrie VK99 Pro'])add(name,'键盘',['258A:01BB'],byTip);
 const rxTips={
    Edifier:'需 64 字节厂商状态接口。接收器和 USB 线使用不同报告，部分固件可能不响应。',
    CM:'需支持电量查询的 C-Media 或兼容接收器，部分批次可能没有电量回传。',
    K03:'仅限 K03S Wireless 7.1 对应的 2.4 GHz 接收器。接线时只识别供电状态。',
    XB:'接收器固件有多种回复格式。开启原厂 XIBERIA HUB 时暂停查询，避免争用。',
    Actions:'仅在指定状态接口尝试读取，接收器可能不响应。同编号版本还需产品名称匹配。',
    Dark:'只匹配 USB 产品名为 DP-HS-1015 的接收器，无充电标志。'
 };
 for(const [,vid,pid,method,name] of read('ReceiverAudio').matchAll(/\(0x(....),0x(....),Method\.(\w+),"([^"]+)"\)/g)){
    const candidate=method=='Actions'||method=='CM'||(method=='Edifier' && !['A00B','A211'].includes(pid)) ||
       (method=='XB' && !['F001','F002','F008','F016'].includes(pid));
    const alias=name.startsWith('HECATE')?'EDIFIER 漫步者 漫步者电竞':name.startsWith('XIBERIA')?'CROCIRIS':
       method=='Dark'?'DP-HS-1015':name.startsWith('Havit')?'海威特':'';
    add(name,'耳机',[vid+':'+pid],rxTips[method]+(candidate?' 该版本待实机确认。':''),alias,candidate?'待验证':'协议适配');
 }
 const audioTips={
    Quantum:'支持带设备信息报告的 2.4 GHz 接收器或 USB 线，读取百分比和充电状态。',
    Legacy:'先确认耳机在线，再读取接收器保存的电量。910 也支持自动上报。',
    Rog:'通过 ROG 接收器查询电量和充电状态。',
    Nova:'通过 SpeedNova 接收器读取左右耳和充电盒，缺失的分项不显示。',
    Open:'通过 ROG 接收器读取左右耳和充电盒，按耳机较低电量显示。',
    Stinger:'通过接收器上报的电压估算电量。充电期间暂停估算。与有线 USB 声卡不同。',
    Scape:'匹配耳机 USB 线或接收器的状态接口。底座上断开时暂不更新。',
    Alienware:'使用耳机的无线接收器。校验电量回复后显示低电量或正常读数。',
    Poly:'通过 BT600 适配器读取电量档位，换算为估计值。'
 };
 for(const [,vid,pid,protocol,name] of read('MoreAudio').matchAll(/\(0x(....),0x(....),Protocol\.(\w+),"([^"]+)"\)/g)){
   if(!audioTips[protocol])throw Error(protocol);
   add(name,'耳机',[vid+':'+pid],audioTips[protocol],protocol==='Poly'?'Plantronics 缤特力 博诣 8200 UC':protocol==='Alienware'?'外星人 戴尔':protocol==='Scape'?'分形工艺':'');
 }
 const pushes=read('profiles/Pushes');
 const modelBytes=pushes.split(' BekenNames =')[1].split('};')[0];
 for(const [,code,name] of modelBytes.matchAll(/\[0x(..)\] = "([^"]+)"/g)){
    const keys=['FA60','FA62'];
    if(/^(08|30|50|73|74|76|77|78|79|90|93)$/.test(code))keys.push('FA65');
    const tip=code=='10'?'接收器上报档位，按 10% 一档换算。':
        /^(85|24)$/.test(code)?'固件电量单位可能不同，无法确定单位的低读数不显示。':
        '唤醒鼠标后等待两次相同的电量上报。充电时可能无法更新百分比。';
    add(name,'鼠标',keys.map(k=>'1D57:'+k),tip);
 }
 add('FURYCUBE G11','鼠标',['1D57:FA60'],'型号码与英菲克 IN9 Pro V2 重合，接收器可能显示两个候选型号。');
 add('Inphic IN10 Pro','鼠标',['1D57:FA65'],'需 8K 接收器的 FF00 状态接口。');
 for(const [,pid,name] of pushes.split(' CableNames =')[1].split('};')[0].matchAll(/\[0x(....)\]="([^"]+)"/g))
    add(name+' · USB 线','鼠标',['1D57:'+pid],'线缆连接时仅识别供电状态，拔线后由接收器上报电量。','','仅识别');
 data('鼠标',[
  'ATK X1 / F1 / A9 Ultimate 星闪|373B:108B 108C 1156 1179 11B5||NearLink',
  'ATK A9 Pro Max|373B:1147 1148 1196',
  'VGN Dragonfly 3 SE|391D:1A01',
  'Darmoshark M2EX|362D:FF10|需匹配的厂商控制接口。',
  'AULA 共用接收器|38A6:2F1A|使用 A HUB 接口查询接收器背后的型号。',
  'MCHOSE G7 MAX|41E4:1204 1001 1003',
  'AJAZZ AJ179 / 英菲克 IN9|249A:5C2F 248A:5C2F 5C2E 5D2E 5E2E||Inphic',
  'AJAZZ 星闪接收器|7768:642E||NearLink',
  'AJAZZ 协议 C 接收器|A8A4:2255 A8A5:2255 A8A7:2213 2214 2218 2222 2224 A8A9:2213 2214 2218 2222 2224',
  'AULA SC380 Pro|258A:0138',
  'AULA V9 Pro+ / X9 系列|320F:22BA',
  'AULA SC580 / EWEADN S9、H2、X23|089D:062F 088D:062E||前行者',
  'EWEADN S9 / Pro / Max / Ultra|372E:1026 1027 1029 103D 105E 106E||前行者',
  'EWEADN X23 Pro / Ryunix Kyu Pro MX1 / Amkette XS|04F3:026F 026E|等设备主动上报，移动后刷新。|前行者',
  'MACHENIKE L7 Mix / L8 Pro / L9 X1|248A:FF4E FF4C FFE1 FFE2 320F:22A4 372E:1026||机械师',
  'MACHENIKE M7 Pro|1A2C:9015||机械师',
  'LINGBAO M1 Pro|088D:052F||灵宝',
  'IQUNIX Q101|3869:6CBE 7D68||铝厂',
  '雷神 ML903 NearLink SE|369B:0234||Thunderobot 星闪',
  '玄派 玄熊猫 P1 星闪|369B:00B3||Metapanda NearLink',
  'HECATE G3M Pro|320F:706E||漫步者 EDIFIER',
  'XIBERIA X7 / Z7 / M7 系列|36F9:AA20 AA22 AA10 AA21 AA23 AA25 AA27 AA28 3554:1111 1112||西伯利亚 CROCIRIS',
  'GravaStar Mercury S1 / S1 Pro / R1|362D:FF1E FF08 FF1A FF1C FF1B FF1D',
  'HyperX Pulsefire Haste / Dart|0951:1727 16E1 03F0:0F8F 048E 028E',
  'HyperX Pulsefire Haste 2 Wireless|03F0:0D97 0F98',
  'Vancer × Arbiter Studio Akitsu|373E:0066 0067',
  'Glorious Model O / D / O 2 Pro / D 2 Pro|258A:2022 2023 2035 201B 2036 201C',
  'Redragon M690 PRO|258A:002E 002F||红龙',
  'Finalmouse 无线系列|361D:0100|361D 下兼容的状态接口。部分电量按电压估算。',
  'Pulsar X2 V3 Mini|3710:5403 3402',
  'Ninjutso Sora V3 / Ten|093A:EB02 E010 EB01 E020 EA01',
  'Incott 8K|093A:522C 622C|移动鼠标后刷新，等设备主动上报。|因科特',
  'Scyrox 无线系列||匹配 395A 下的专用接口。',
  'Darmoshark / Motospeed 8K 系列|0BDA:FFE0|部分 Realtek 接收器。|达摩鲨 摩豹 M3 M5 N3 M2',
  'Darmoshark M3 / M3S / N3|248A:FF30 FF31 FF12 FF10 FF18|适配对应 Telink 接口。',
  'Darmoshark Nordic 接收器|1915:0723 0725 0734 0801 0805|多型号共用，按接收器响应识别。|达摩鲨'
 ]);
 for(const [platform,vendor] of [['Nordic','1915'],['Realtek','0BDA']])
   for(const [,pid,name] of brand('Darmoshark').split(platform+'Mice =')[1].split('};')[0].matchAll(/\[0x(\w{4})\] = "([^"]+)"/g))
     add(name,'鼠标',[vendor+':'+pid],platform+' 方案鼠标编号，接收器可使用不同编号。',name.startsWith('Motospeed')?'摩豹':'达摩鲨');
 for(const [section,vendor,tip] of [['Cables','258A','USB 线接入时需具有兼容的功能报告。'],['Gcome','19F5','部分 G-COME 平台的控制接口。']])
    for(const [,pid,name] of brand('RkKeyboard').split('[] '+section+' =')[1].split('];')[0].matchAll(/\(0x(\w{4}), "([^"]+)"\)/g))
       add(name,'键盘',[vendor+':'+pid],tip,'Royal Kludge');
 for(const [,name,cable,dongle] of brand('Aula').split('[] Models =')[1].split('];')[0].matchAll(/\("([^"]+)", 0x(\w{4}), (?:0x(\w{4})|-1)\)/g))
   add(name,'鼠标',list('38A6',[cable,dongle].filter(Boolean).join(' ')),'多个型号共用接收器，需匹配控制接口。');
 for(const [,name,ids] of brand('AjazzDevices').matchAll(/\("(AJAZZ [^"]+)", \[([^\]]+)\]\)/g))
   add(name,'鼠标',list('363C',ids.replaceAll('0x','').replace(/,\s*/g,' ')),'仅适用于 AHUB 兼容接口。');
 data('手柄',[
  'Steam Controller 无线接收器|28DE:1304 1305|按接收器槽位读取控制器状态。|Valve',
  '北通 BETOP 鲲鹏等系列|20BC:5126 5128 5125 5127 20DD:5128|部分接收器和 USB 线支持手柄状态报告。鲲鹏 20 Elite 接收器 5191 未适配。|Kunpeng',
  '飞智 Flydigi APEX 系列|37D7:2401 2501 2502|适配 37D7 下的部分专用接收器和有线接口。|八爪鱼',
  '盖世小鸡 GameSir|3537:1098 1033 103D|适配部分 3537 接收器和有线接口。',
  '八位堂 8BitDo|2DC8:6009 6003|需兼容的 D-input 模式。|八位堂',
  'NVIDIA SHIELD|0955:7214|通过 USB 查询手柄电量。|英伟达'
 ]);
};
