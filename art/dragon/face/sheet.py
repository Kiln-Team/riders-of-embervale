"""after.py: her face, today beside new, in pairs -> face-after.jpg (only our own dragon in it)"""
import os,sys; from PIL import Image,ImageDraw,ImageFont
D=os.path.dirname(os.path.abspath(__file__)); H=D+'/../mac/last/'; F=lambda s,b=0: ImageFont.truetype('/usr/share/fonts/liberation/LiberationSans-%s.ttf'%('Bold' if b else 'Regular'),s); W=1944
ROWS=[
 ('From the player\'s distance (camera 4.5 m behind the player: my guess)',340,('s_eat','s_daz'),'She looks the same but for the orange patch (1). From here nobody sees 5, 6, 7 and 8; 3 shows only as a darker line at the big teeth.'),
 ('',340,('s_lie','s_roar'),''),
 ('Mouth wide open in the roar',353,('c_throat','c_corneropen'),'1  dark wet flesh, an ember only deep in the throat.   2  no scales inside the jaws any more.   4  the corner is smooth bare cheek skin, the pink tear is gone.'),
 ('With fire',353,('c_throatfire','s_fire'),'In my pictures the throat is lit as before, and the grey rim of scales in front of it is gone. The game has no such light of its own: see the message.'),
 ('Eye',353,('c_eyeopen','c_eyehalf'),'5  black slit, fine rays, dark rim. The yellow is measured the same, not brighter.'),
 ('Shut eye, corner of the shut mouth',353,('c_eyeshut','c_cornershut'),'6  about half of the dark specks are gone, a few small ones stay (only visible from half a metre, in the blink).'),
 ('Teeth, gums, tongue',353,('c_teethup','c_teethdown'),'3  a collar of gum round each root, the root yellower.   8  the tongue without the corner at its side.'),
 ('Front and nostril',353,('c_front','c_nose'),'7  a real dark opening instead of the ragged crack.'),
 ('The copper dragon',353,('s_eat:nb:fb','c_throat:nb:fb'),''),
]
def fit(im,w,h): k=max(w/im.width,h/im.height); a=im.resize((round(im.width*k),round(im.height*k)),Image.LANCZOS); x,y=(a.width-w)//2,(a.height-h)//2; return a.crop((x,y,x+w,y+h))
def wrap(d,t,f,w):
    o=['']
    for q in t.split(' '):
        if d.textlength(o[-1]+' '+q,font=f)>w: o.append(q)
        else: o[-1]=(o[-1]+' '+q) if o[-1] else q
    return o
S=Image.new('RGB',(W,5200),(24,25,27)); d=ImageDraw.Draw(S); y=10; d.text((12,y),'Her face, today (left) and new (right) in pairs',font=F(30,1),fill=(240,240,240)); y+=48; w=(W-4-4-16)//4
for t,h,P,c in ROWS:
    if t: d.text((12,y),t,font=F(22,1),fill=(235,200,120)); y+=32
    for i,p in enumerate(P):
        n,a,b=(p.split(':')+['new','f'])[:3]
        for j,k in enumerate((a,b)):
            X=i*(2*w+4+16)+j*(w+4); S.paste(fit(Image.open(f'{H}{n}-{k}.jpg').convert('RGB'),w,h),(X,y)); l=('today','new')[j]; q=F(17,1); d.rectangle((X,y,X+d.textlength(l,font=q)+14,y+24),fill=(24,25,27)); d.text((X+7,y+3),l,font=q,fill=(255,255,255) if j else (190,190,190))
    y+=h+6
    for q in (wrap(d,c,F(20),W-24) if c else []): d.text((12,y),q,font=F(20),fill=(225,225,225)); y+=26
    y+=10
S.crop((0,0,W,y)).save(D+'/face-after.jpg',quality=91); print(W,y)
