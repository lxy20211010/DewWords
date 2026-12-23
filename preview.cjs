const path=require('node:path'),fs=require('node:fs');
const {Version}=require('./src/manifest.json');
const output='../outputs/DewWords-'+Version+'-';
const {createCanvas,ImageData}=require(require.resolve('@napi-rs/canvas',{paths:[__dirname,path.dirname(process.execPath)]}));
fs.mkdirSync('../outputs',{recursive:true});
const {w,h,main,padMain,chinese,chineseKey,all,selected,tw,th}=JSON.parse(fs.readFileSync('art/render.json'));
const pixels=fs.readFileSync('art/pixels.raw');
const canvas=createCanvas(w,h),c=canvas.getContext('2d');
let random=31241;function rand(){random=(random*16807)%2147483647;return random/2147483647;}
function scene(){
const bg=createCanvas(w/3,h/3),g=bg.getContext('2d');
const R=(x,y,b,a,col)=>{g.fillStyle='#'+col;g.fillRect(Math.floor(x),Math.floor(y),b,a)};
for(let j=0;j<10;j++)R(0,j*10,308,10,['699fc4','73b2d2','82c4d9','94d3e3','a5dfeb','b4e4ea','cfebe1','f5e1b1','f3da9c','ddca94'][j]);
for(const [x,y] of [[7,10],[197,16],[252,6],[100,1],[33,37],[145,29]]){
    for(let k=0;k<8;k++){let s=1+Math.floor(rand()*7),dx=x+Math.floor(rand()*38);R(dx,y+8-s,s*2,s+1,'ffe7ba');R(dx+1,y+7-s,s*2-2,s,'fff4d0');}
    R(x-2,y+9,48,1,'fff1cc');R(x+21,y+12,14,1,'ffefce')
}
for(let layer=0;layer<3;layer++){
    let v=0;
    for(let i=0;i<308;i++){
        v=v*.84+rand()*2-1;
        let j=28+14*layer+Math.sin(i/17+layer*5)*8+Math.sin(i/33+layer)*3+v;
        R(i,j,1,80,['718ead','5c8090','557f70'][layer]);
        if(layer==0){R(i,j,1,2,'a7bec6');if(j<23)R(i,j+2,1,23-Math.floor(j),'afc7cf');}
    }
}
function tree(x,y,s,back){
    R(x-1,y-s,3,s,'573828');
    let pal=back?['3e6c59','4c8162','65945c']:['274d43','327058','50934c'];
    for(let a=4;a>=0;a--){
        let size=Math.max(2,Math.floor(s*(.14+a*.026))),cy=y-s+Math.floor(s*.15*a);
        for(let i=0;i<size*1.9;i++){
            let radius=Math.round(i*.5)+Math.round(rand()*.8);
            R(x-radius,cy+i,radius*2+1,1,pal[0]);R(x-radius+1,cy+i,radius+1,1,pal[1]);if(i%2===0)R(x-radius+1,cy+i,2,1,pal[2]);
        }
    }
}
for(let i=0;i<76;i++)tree(i*4,86+Math.floor(rand()*6),Math.floor(14+rand()*26),true);
R(0,85,308,90,'7ba34a');R(0,100,308,76,'8bb249');R(0,125,308,40,'a6c754');
for(let i=0;i<2500;i++){
    let x=rand()*308,y=84+rand()*78;
    R(x,y,1+Math.floor(rand()*5),1,['b5cc55','729b46','62943e','bad064'][i%4]);
}
for(let i=0;i<14;i++){let x=i%2==0?rand()*49:308-rand()*47;tree(Math.floor(x),98+Math.round(rand()*13),35+Math.round(rand()*52),false);}
for(let y=100;y<162;y++){
   let x=145+Math.round(10*Math.sin(y/7)+rand()*3);
   R(x-y+101,y,(y-80)*2,1,'d6a769');R(x-y+104,y,(y-82)*2,1,'e7bb77');
   for(let j=0;j<3;j++)R(x-y+109+rand()*(y-93)*1.65,y,1+Math.floor(rand()*4),1,j===1?'c9965a':'f4d38c');
}
for(let x of [0,200]){
    for(let y of [114,121]){R(x,y,109,5,'653922');R(x,y,109,3,'b46835');R(x,y,109,1,'eca457');}
    for(let i=x+3;i<x+110;i+=21){
        R(i,110,6,19,'623a27');R(i+1,111,4,16,'b96c34');R(i+1,111,1,15,'eaa254');R(i+2,113,2,1,'70422b');R(i+2,122,2,1,'754732');
    }
}
for(let m=0;m<150;m++){
 let x=rand()*308,y=128+rand()*37;if(x>86&&x<241)continue;
 R(x,y-3,1,5,'477333');R(x-1,y,3,1,'648e38');
 if(m%3===0){R(x-1,y-4,3,2,m%2?'fff7b8':'ffb790');R(x,y-5,1,4,'ffefa8');R(x,y-4,1,1,'de8d33');}
}
c.imageSmoothingEnabled=false;c.drawImage(bg,0,0,w,h);
}
function paint(cmds){
    for(let [sx,sy,sw,sh,x,y,ww,hh,rgb] of cmds){
        let tile=createCanvas(sw,sh),ctx=tile.getContext('2d'),d=ctx.createImageData(sw,sh);
        for(let k=0;k<sw*sh;k++){
            let off=4*((sy+Math.floor(k/sw))*tw+sx+k%sw);
            for(let ch=0;ch<3;ch++) d.data[k*4+ch]=Math.round(pixels[off+ch]*((rgb>>(16-8*ch))&255)/255);
            d.data[k*4+3]=pixels[off+3];
        }
        ctx.putImageData(d,0,0);
        c.imageSmoothingEnabled=false;c.drawImage(tile,x,y,ww,hh);
    }
}
scene();
const landscape=createCanvas(w,h);
landscape.getContext('2d').drawImage(canvas,0,0);
paint(main);
let png=canvas.toDataURL('image/png');
c.drawImage(landscape,0,0);paint(padMain);
let controls=canvas.toDataURL('image/png');
let parts={};
const wav=k=>'data:audio/wav;base64,'+fs.readFileSync('sound/'+k+'.wav').toString('base64');
const layer=cmds=>{c.clearRect(0,0,w,h);paint(cmds);return canvas.toDataURL('image/png')};
const caption=layer(chinese),captionKey=layer(chineseKey);
for(const t of all){
 if(parts[t.active])continue;
 c.clearRect(0,0,w,h);paint(t.draw);
 const pic=canvas.toDataURL('image/png');
 c.clearRect(0,0,w,h);paint(t.padDraw);
 parts[t.active]={pic,pad:canvas.toDataURL('image/png'),step:t.step,sound:wav(t.active),slow:wav('slow'+t.active),male:wav('male'+t.active),maleSlow:wav('maleslow'+t.active),text:t.entry.Head+'  '+t.entry.Meaning};
}
c.drawImage(landscape,0,0);paint(padMain);paint(all[selected].padDraw);
fs.writeFileSync(output+'手柄预览.png',canvas.toBuffer('image/png'));
c.drawImage(landscape,0,0);paint(padMain);paint(chinese);
fs.writeFileSync(output+'翻译预览.png',canvas.toBuffer('image/png'));
const dialogue=fs.readFileSync('lexicon/dialogue.tsv','utf8').split(/\r?\n/).map(line=>line.split('\t'));
function example(npc,key,term,scene){
 const [,,,tag,meaning,other,note]=dialogue.find(r=>r[0]===npc&&r[1]===key&&r[2]===term);
 return `<details><summary>${scene} · <b>${term}</b></summary>
   <strong>${meaning}</strong> ${other==='-'?'':'　其他义　'+other}
   ${note==='-'?'':'<p>💡 '+note+'</p>'}</details>`;
}
const examples=[
 example('Elliott','summer_Sun4','could use','艾利欧特想找人聊天'),
 example('Alex','AcceptGift_(O)289','could use','亚历克斯谈到用重物锻炼'),
 example('Elliott','summer_Sun4','company','艾利欧特需要的是什么'),
 example('Robin','AcceptGift_(O)Book_Woodcutting','what kind of','罗宾收到一本书')
];
let html=fs.readFileSync('preview-template.html','utf8').replaceAll('DEW_VERSION',Version).replace('DEW_EXAMPLES',examples.join(''))
.replace('DEW_DATA',JSON.stringify({parts,selected,png,controls,caption,captionKey,boxes:all.map(t=>({...t.pos,id:t.active})),sentence:wav(-1),slowPage:wav('slow-1'),malePage:wav('male-1'),maleSlowPage:wav('maleslow-1')}));
fs.writeFileSync(output+'查词试听.html',html);
console.log('ready',Object.keys(parts).length,html.length)
