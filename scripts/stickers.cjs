// Optional art generator. Run with Node and Playwright. Shipping builds use the checked-in PNGs.
const {chromium}=require('playwright'),fs=require('fs'),path=require('path')
const names=['Professor','Channel 3','Orc','Troll','Goblin','Tauren']
const ids=['01','02','07','08','09','13']
const labels=['Brass','Porcelain','Night shift','Classic','Portable','Arcade','Iron jaw','War paint','Red crest','Wild hair','Frost','Topknot','Pickpocket','Pierced','Scout','Longhorn','Snowcap','Highland']
const black='#1a1426',white='#fff5cf',red='#ff5058',gold='#ffbf29',blue='#29caff',mint='#66ffb4',steel='#59698d'
function draw(i,v,e){
let s=''
function shape(color,d,l=3){s+='<path d="'+d+'Z" fill="'+color+'" stroke="'+black+'" stroke-width="'+l+'" stroke-linejoin="round"/>'}
function both(...args){shape(...args);s+='<g transform="translate(120 0) scale(-1 1)">';shape(...args);s+='</g>'}
function dot(x,y,r,c,l=3){s+='<circle cx="'+x+'" cy="'+y+'" r="'+r+'" fill="'+c+'" stroke="'+black+'" stroke-width="'+l+'"/>'}
function twins(x,y,r,c,l){dot(x,y,r,c,l);dot(120-x,y,r,c,l)}
function head(c){shape(c,'M21 45L35 26H85L99 45V79L78 101H42L21 79')}
function ear(c){both(c,'M39 42L3 27L14 57L34 70');both('#ec7673','M29 48L14 39L24 56',0)}
let eye=black,c
switch(i){
case 0:
twins(17,56,11,[gold,'#ef7661','#69dfdb'][v])
dot(60,55,44,['#526284','#ffefcd','#373354'][v])
if(v===0){
shape(black,'M39 51H81V57H39',0)
twins(39,54,18,gold);twins(39,54,13,black,0);eye=white
both('#42d569','M60 101L39 91V113L60 106')
dot(60,103,6,'#42d569')
}else if(v===1){
shape(black,'M23 49L32 37H88L97 49V59L89 66H31L23 59')
eye='#82f3ec'
}else{
twins(40,54,17,'#9a96e8');twins(40,54,14,black,0)
eye='#76fbe4'
both('#fa7096','M60 100L44 94V110L60 105')
dot(60,102,5,gold)
}
break
case 1:
if(v===0){
shape('#f56b44','M10 33L18 25H102L110 33V91L102 99H18L10 91')
shape(black,'M20 41L26 35H94L100 41V82L94 88H26L20 82')
eye=mint
}else if(v===1){
shape(gold,'M14 17H106V101H14')
shape(black,'M21 25H99V88H21')
shape(white,'M25 93H48V96H25',0);dot(92,94,3,red,1);dot(82,94,3,black,0)
eye='#ffbc44'
}else{
shape('#b08cff','M6 40L23 22H97L114 40V82L96 100H24L6 82')
shape(black,'M17 44L28 32H92L103 44V78L92 90H28L17 78')
eye='#ffa4d9'
both('#94edff','M21 86H36L40 91H26',0)
}
break
case 2:
c=['#79c453','#46b597','#a1c846'][v]
ear(c);head(c)
if(v===0)shape(black,'M30 34L38 17L47 23L58 9L68 21L83 16L92 35L62 29')
if(v===1){both(white,'M32 30L45 25L53 49L42 38L35 45',0);twins(13,55,5,gold,2)}
if(v===2){shape('#eb4948','M46 37L41 14L53 20L64 6L70 18L81 14L73 38');twins(39,37,3,black,0)}
shape(c,v===1?'M22 65H98V87L78 105H42L22 87':'M24 66L39 60H81L96 66V94L82 105H38L24 94')
if(v===0){dot(60,63,5,gold,2);shape(steel,'M26 85L44 98H76L94 85V96L80 107H40L26 96');twins(41,101,2,white,0)}
else twins(55,63,2,black,0)
break
case 3:
c=['#62d4e8','#92abff','#61d6b0'][v]
ear(c);head(c)
if(v===0)shape('#ff5480','M21 47L11 21L34 29L21 8L54 19L75 4L73 19L105 10L95 29L107 26L98 46L75 35L63 43L44 34')
if(v===1){shape('#f6fafb','M20 44L12 19L33 30L23 8L54 20L61 5L74 20L100 10L94 27L108 22L96 44L71 30L56 41L42 31');twins(15,57,5,gold,2)}
if(v===2){shape('#493570','M39 17L52 4H72L84 17L72 28H45');shape(gold,'M46 21H74V29H46');shape('#493570','M21 46L30 30L48 25H72L90 30L99 46L76 35L60 41L42 35')}
if(v!==1)twins(45,96,5,gold)
break
case 4:
c=['#add83b','#88d549','#bbdf67'][v]
both(c,['M36 38L3 12L8 43L17 55L38 62','M36 41L2 31L11 54L33 64','M36 43L12 6L10 42L17 56L38 62'][v])
both('#ff926d',['M30 42L10 25L17 44L29 52','M29 47L12 39L17 49L27 55','M29 44L16 23L17 44L29 52'][v],0)
twins(13,51,5,gold,2)
if(v===1)twins(8,40,4,gold,2)
shape(c,'M23 45L39 24L70 20L93 37L98 67L60 105L22 67')
if(v===0)shape('#58304c','M24 42L33 22L55 13L86 17L98 36L74 30L52 39L55 31',2)
if(v===1)shape('#433046','M32 33L43 15L49 19L64 7L61 17L88 15L75 28L49 26')
if(v===2){shape('#df4944','M23 43L31 24L62 16L89 25L97 43L61 35');dot(60,28,5,gold,2)}
break
case 5:
c=['#af5d39','#fff0cd','#db6a31'][v]
both(c,'M36 47L4 41L10 57L30 66')
both(white,['M40 27L17 22L5 7L5 32L28 46','M35 42L12 35L15 7L25 24L41 22','M34 42L8 30L4 12L27 26L43 24'][v])
shape(c,'M20 49L30 27L60 19L90 27L100 49L94 84L78 101L60 111L42 101L26 84')
if(v===0)shape('#5e3030','M25 42L34 19L52 23L68 9L69 18L88 19L95 42L76 34L61 45L49 33')
if(v===1){both('#734037','M25 43L38 32L54 48L49 62L25 64',0);eye=white;shape('#934936','M43 24L54 12L67 21L75 15L80 27L60 39')}
if(v===2)shape('#ff9a36','M19 52L23 25L45 15L67 19L84 12L81 21L97 25L102 53L76 37L72 44L58 35L46 47L39 39')
shape(['#f7b48a','#ffada4','#ffce94'][v],'M29 76L42 60H78L91 76V89L75 102H45L29 89')
twins(50,68,3,black,0)
if(v===0)dot(60,72,5,gold,2)
break
}

const happy='M28 59L39 46L50 59L46 62L39 55L32 62'
const squeeze='M28 44L51 54L28 64L27 58L39 54L27 50'
const pixel='M29 60V51H35V46H44V51H50V60H44V55H35V60'
const heart='M39 65L26 52L28 45L34 43L39 47L45 43L51 45L52 52'
const closed='M28 50L39 55L50 50L50 56L39 61L28 56'
const drop='M29 59L7 69L6 80L16 85L26 79'
const star='M39 40L43 49L53 49L45 56L48 66L39 60L30 66L33 56L25 49L35 49'
const happyEyes=i===1?pixel:happy
const rose='#ff3970'
function mirror(fn){s+='<g transform="translate(120 0) scale(-1 1)">';fn();s+='</g>'}
function pop(x,y){dot(x,y,9,white,2);dot(x,y,4,black,0)}
function blush(){both('#ff8383','M25 63H40V69H25',0)}
function tear(){shape(blue,'M33 58L22 75L26 82H36L40 75',2)}
function sweat(){shape(blue,'M94 14L80 35L84 43L95 46L103 40L104 32',2)}
switch(e){
case 'Joy':case 'Tongue':case 'Sweat':
 both(eye,i===1&&v!==2?pixel:([2,4].includes(i)&&v!==1)||(v===2&&i!==0)||(i===3&&v===1)?squeeze:happy,0);break
case 'Love':both(rose,heart,1.7);break
case 'Starstruck':both(gold,star,1.6);break
case 'Cool':
 both(black,'M23 44H58L54 59L48 65H31L25 58')
 shape(black,'M52 46H68V51H52',0);both('#8adec9','M29 48H40L31 57',0)
 if(i<2)both(white,'M23 44H57L53 59L48 64H31L25 58',1),both(black,'M26 47H54L50 58L46 61H33L28 56',0),both(blue,'M30 49H39L31 56',0)
 break
case 'Wow':case 'Panic':pop(39,53);pop(81,53);break
case 'Wink':case 'Kiss':shape(eye,squeeze,0);dot(81,54,6,eye,0);break
case 'Sob':case 'Angry':case 'Sad':
 both(eye,e==='Angry'?'M26 43L51 52V58L42 56L38 62L32 61L32 53L26 50':'M26 53L48 43L49 49L27 59',0)
 if(e==='Sad')twins(40,55,4,eye,0)
 break
case 'Goofy':pop(38,53);dot(82,53,6,eye,0);break
case 'Eye-roll':twins(39,53,10,white,2);twins(39,48,4,black,0);break
case 'Sleeping':case 'Relieved':both(eye,closed,0);break
case 'Confused':shape(eye,'M28 56L48 48V54L28 62',0);dot(81,53,6,eye,0);break
case 'Dizzy':both(eye,'M29 47L33 43L39 49L45 43L49 47L43 53L49 59L45 63L39 57L33 63L29 59L35 53',0);break
case 'Blank':case 'Nervous':case 'Party':case 'Smile':twins(39,54,5,eye,0);break
default:both(eye,happyEyes,0)
}
if(['Blush','Kiss','Relieved'].includes(e))blush()
let y=[0,-3,4,4,1,8][i]
s+='<g transform="translate(0 '+y+')">'
const lip=i===1||i===0&&v!==1?eye:black
switch(e){
case 'Wow':case 'Sleeping':case 'Dizzy':case 'Panic':
 dot(60,80,e==='Sleeping'?5:e==='Panic'?12:9,black,i===1?2:0)
 if(lip!==black)dot(60,80,e==='Sleeping'?5:e==='Panic'?12:9,eye,0)
 else if(e!=='Sleeping')shape(rose,'M55 85L60 81L65 85L60 88',0)
 break
case 'Angry':case 'Sad':case 'Sob':
 shape(lip,'M40 85L49 74L60 71L71 74L80 85L77 89L67 81H53L43 89',0)
 if(e==='Sob'){shape(black,'M40 87L50 74H70L80 87L60 84');shape(red,'M48 86L60 79L72 86',0)}
 break
case 'Eye-roll':case 'Blank':shape(lip,'M47 76H73V81H47',0);break
case 'Kiss':case 'Party':shape(lip,'M51 69L68 75L62 79L68 83L51 89L50 84L58 79L50 74',0);break
case 'Confused':shape(lip,'M43 79L66 73L78 78L75 83L65 79L44 85',0);break
case 'Smile':case 'Blush':case 'Relieved':case 'Cool':case 'Wink':
 shape(lip,'M39 72L53 79H67L81 72L79 78L67 85H53L41 78',0);break
case 'Grin':case 'Nervous':
 shape(white,e==='Grin'?'M35 68L60 72L85 68L73 85L60 89L47 85':'M40 72H80V85H40',2.5)
 if(e==='Nervous')for(let x of [50,60,70])shape(black,'M'+x+' 73v11h2V73',0)
 break
default:
 shape(black,'M35 68L60 71L85 68L74 86L60 92L46 86',2)
 shape(white,'M39 70L60 73L81 70L76 76H44',0)
 if(e==='Tongue'||e==='Goofy')shape(rose,'M50 79H70V91L64 97H56L50 91',2)
 else shape('#ff5871','M49 85L60 81L71 85L60 90',0)
}
if(i===2||i===3)both(white,['M43 85L32 79L30 61L47 79','M45 86L34 79L29 55L49 80','M44 85L32 78L35 65L47 79'][v],2)
if(i===4&&['Joy','Love','Goofy','Tongue','Starstruck','Sweat'].includes(e))both(white,'M41 71L51 72L47 81',0)
s+='</g>'
if(i===3)shape(['#38b4d7','#778aeb','#3cbe99'][v],'M49 62L54 58H66L71 62L67 70H53',2)
if(i===4)shape(c,'M54 58L60 69L74 61',2)
if(e==='Joy')both(blue,drop,2.5)
if(e==='Sob')both(blue,'M29 58L39 54L28 92L12 97L19 85',2)
if(e==='Sad')tear()
if(e==='Sweat'||e==='Panic'||e==='Nervous')sweat()
if(e==='Kiss'){s+='<g transform="translate(58 31)">';shape(rose,heart,2);s+='</g>'}
if(e==='Sleeping'){for(let n of [0,1]){s+='<g transform="translate('+(70+21*n)+' '+(26-21*n)+')">';shape(white,'M0 0H20V5L10 14H20V20H0V15L10 6H0',1.8);s+='</g>'}}
if(e==='Angry')for(let angle of [0,90,180,270]){s+='<g transform="rotate('+angle+' 92 21)">';shape(red,'M79 13L88 14L89 6L91 19L78 17',1.6);s+='</g>'}
if(e==='Party'){
 shape(gold,'M29 29L43 3L65 31');shape(rose,'M35 19L39 12L57 21L62 28',0)
 shape('#ec6ed9','M66 76L108 70V94L66 82',2)
 shape(gold,'M86 75L92 74V89L86 87',0)
 shape(blue,'M92 9L99 5L108 18L101 22',2);shape(red,'M6 82L15 77L22 88L12 93',2)
}
if(e==='Confused')shape(gold,'M80 14L88 6H102L109 13V22L99 29V34H91V25L100 18L97 14H92L88 20',2),dot(95,40,4,gold,1)
return '<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 120 120" width="600" height="600">'+s+'</svg>'
}
const emotions='Joy Smile Love Cool Grin Wow Wink Blush Sob Angry Tongue Kiss Goofy Starstruck Eye-roll Sad Sweat Party Sleeping Confused Dizzy Nervous Blank Relieved Panic'.split(' ')
const root=path.resolve(__dirname,'../Stickers/Packs')
const characters=labels.map((name,k)=>ids[Math.floor(k/3)]+'ABC'[k%3]+' '+names[Math.floor(k/3)]+' '+name)
const mix=[11,2,14,3,17,8,1,15,6,10,4,9,12,7,0,5,13,16,3,11,6,1,14,17,10]
async function build(){
fs.mkdirSync(root,{recursive:true})
const browser=await chromium.launch(process.env.CHROME_PATH?{executablePath:process.env.CHROME_PATH}:{})
try{
 const p=await browser.newPage()
 const mixed=[]
 for(const [k,character] of characters.entries()){
  const dir=path.join(root,character)
  fs.mkdirSync(dir,{recursive:true})
  const images=await p.evaluate(async sources=>{
   const canvas=document.createElement('canvas')
   canvas.width=canvas.height=600
   const g=canvas.getContext('2d'),result=[]
   for(const svg of sources){
    const img=new Image()
    img.src='data:image/svg+xml,'+encodeURIComponent(svg)
    await img.decode()
    g.clearRect(0,0,600,600)
    g.drawImage(img,0,0)
    result.push(canvas.toDataURL().split(',')[1])
   }
   return result
  },emotions.map(e=>draw(Math.floor(k/3),k%3,e)))
  images.forEach((data,n)=>{
   const file=String(n+1).padStart(2,'0')+'-'+emotions[n]+'.png'
   fs.writeFileSync(path.join(dir,file),Buffer.from(data,'base64'))
   if(k===mix[n])mixed[n]=character+'/'+file
  })
 }
 fs.writeFileSync(path.join(root,'Mixed.txt'),mixed.join('\n')+'\n')
}finally{await browser.close()}
}
build().catch(e=>{console.error(e);process.exitCode=1})
