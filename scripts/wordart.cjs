// Regenerate the shared word stickers with Playwright on Windows with Office-era fonts.
const {chromium}=require('playwright')
const fs=require('fs'),path=require('path')
const folder=path.resolve(__dirname,'../Stickers')
const words=['COOL','SWAG','LOL','BRUH','NICE!','OMG','OOPS!','YEP','NOPE','LET’S GO!']
async function run(){
 const browser=await chromium.launch({executablePath:process.env.CHROME_PATH||'C:/Program Files/Google/Chrome/Application/chrome.exe'})
 try{
 const p=await browser.newPage()
 const images=await p.evaluate(words=>{
 const canvas=(width,height)=>Object.assign(document.createElement('canvas'),{width,height})
 // Typeface, face ramp, outline, extrusion ramp, depth, slant and baseline shift.
 const presets=[
 ['900 300px Arial Black','002795 4284dd e9feff ffffff 06124f 095bca b1faff','002766','051036 1a4794 001649',56,.18],
 ['bold 300px Times New Roman','fe0019 ff9100 ffff00 13ec00 04dffc 1522ff 9000d7','250037','685d78',15,0],
 ['normal 300px Impact','ffff00 ffea00','100000','260000 e23500 900000',108,0],
 ['900 300px Arial Black','430388 dca2ff 904bea 33168e','300272','220055 490389',31,0],
 ['bold italic 300px Times New Roman','ffffff ffffea','000086','0000ba 2089ff 0021a7',57,0],
 ['bold 300px Times New Roman','804600 fff18b fffbdc cf8809 714201 ffb520 fff5ae','733605','401d00 c37a09 683500',40,0],
 ['bold 300px Comic Sans MS','ffef00 ff8900 ff0000','860000','640000',17,0],
 ['900 300px Arial Black','c5fffb 009999 003c63','052955','00404f 46cdcc 006587',73,.1],
 ['900 300px Arial Black','ff0000 ee0000','000000','000000',27,0],
 ['normal 300px Impact','191ba7 617aff edffff 65c6ff 1737c0','00006b','050460 4142e9 00006b',49,.14]
 ]
 return words.map((word,i)=>{
  const [font,colors,edge,shadows,depth,slant]=presets[i]
  const src=canvas(1500,540),g=src.getContext('2d')
  g.font=font
  const m=g.measureText(word), h=[330,320,395,310,310,340,295,340,325,250][i]
  const sx=1120/(m.actualBoundingBoxLeft+m.actualBoundingBoxRight),sy=h/(m.actualBoundingBoxAscent+m.actualBoundingBoxDescent)
  g.translate(190+m.actualBoundingBoxLeft*sx-h*slant/2,70+sy*m.actualBoundingBoxAscent)
  g.transform(sx,0,-slant*sy,sy,0,0)
  const grad=i===1?g.createLinearGradient(-m.actualBoundingBoxLeft,0,m.actualBoundingBoxRight,0):g.createLinearGradient(0,-m.actualBoundingBoxAscent,0,m.actualBoundingBoxDescent)
  colors.split(' ').forEach((c,k,list)=>grad.addColorStop(i===0?[0,.24,.44,.49,.501,.7,1][k]:k/(list.length-1),'#'+c))
  g.lineJoin='round'
  g.strokeStyle='#'+edge
  g.lineWidth=[8,6,13,8,15,8,9,7,12,20][i]
  g.strokeText(word,0,0)
  if([0,3,5,7,8,9].includes(i)){
   g.lineWidth=i===9?7:3;g.strokeStyle=i===8?'#ffff00':'#ffffff';g.strokeText(word,0,0)
  }
  g.fillStyle=grad;g.fillText(word,0,0)
  // Bend both edges independently, preserving sharp edges on the glyphs.
  const face=canvas(1500,1024),f=face.getContext('2d')
  for(let x=0;x<1500;x++){
   const u=(x-750)/560,q=u*u,r=Math.sin(u*Math.PI)
   const y=[60*r,238*q,72*q,-108*r,-123*u,130*q,83*r,-102*u,-97*q,142*q-72*u][i]
   const scale=[1,1-.17*q,1.15-.4*q,1,1+.22*u,1-.34*q,1-.2*q,1-.25*u,.78+.45*q,1-.15*q][i]
   f.drawImage(src,x,0,1,540,x,214+y+(70+h/2)*(1-scale),1,540*scale)
  }
  const out=canvas(1500,1024),ctx=out.getContext('2d')
  // Perspective extrusion for block text and hard offset shadows for flat styles.
  const flat=[1,6,8].includes(i)
  for(let d=depth;d>0;d-=flat?depth:1){
   const ratio=i===2?1-d*.0024:1
   ctx.drawImage(face,(1-ratio)*750+d*[.85,1,0,.9,-1,.8,1,-1,.96,-1][i],(1-ratio)*460+d,1500*ratio,1024*ratio)
  }
  ctx.globalCompositeOperation='source-in'
  const side=ctx.createLinearGradient(0,185,0,760)
  shadows.split(' ').forEach((c,k,list)=>side.addColorStop(k/Math.max(1,list.length-1),'#'+c))
  ctx.fillStyle=side;ctx.fillRect(0,0,1500,1024)
  ctx.globalCompositeOperation='source-over';ctx.drawImage(face,0,0)
  const data=ctx.getImageData(0,0,1500,1024).data
  let l=1500,t=1024,r=0,b=0
  for(let n=3;n<data.length;n+=4)if(data[n]){
   const x=(n>>2)%1500,y=Math.floor(n/6000)
   l=Math.min(l,x);r=Math.max(r,x);t=Math.min(t,y);b=Math.max(b,y)
  }
  if(l<12||r>=1488||t<12||b>=1012)throw Error('Clipped lettering '+word)
  const w=r-l+25,height=b-t+25
  const result=canvas(1024,Math.round(height*1024/w)),dst=result.getContext('2d')
  dst.imageSmoothingQuality='high'
  dst.drawImage(out,l-12,t-12,w,height,0,0,1024,result.height)
  return result.toDataURL().split(',')[1]
 })
 },words)
 images.forEach((png,i)=>fs.writeFileSync(path.join(folder,(21+i)+'-'+words[i].replace('’','')+'.png'),Buffer.from(png,'base64')))
 }finally{await browser.close()}
}
run().catch(e=>{console.error(e);process.exitCode=1})
