import numpy as np, sys
from PIL import Image, ImageDraw, ImageFont, ImageFilter
OUT=sys.argv[1]; rng=np.random.default_rng(3)
F='/usr/share/fonts/truetype/'
def font(n,s): return ImageFont.truetype(F+n,s)
def noise(w,h,amt,scale=1):
    g=rng.normal(0,amt,(h//scale,w//scale)).astype(np.float32)
    return np.asarray(Image.fromarray(((g+0.5)*255).clip(0,255).astype(np.uint8)).resize((w,h),Image.BILINEAR),np.float32)/255-0.5
def age(img, stain=0.15, grain=0.04):
    a=np.asarray(img.convert('RGB'),np.float32)/255; h,w,_=a.shape
    a+= (noise(w,h,grain)*1.0)[...,None]
    blot=noise(w,h,0.5,64); a-= (np.clip(blot,0,1)*stain)[...,None]*np.array([0.3,0.5,0.9])
    return Image.fromarray((a.clip(0,1)*255).astype(np.uint8))

# Tin labels: wraps once round the cylinder (u 0..1), v = height.
def tin(name, brand, product, sub, colA, colB):
    w,h=1024,512; im=Image.new('RGB',(w,h),colA); d=ImageDraw.Draw(im)
    d.rectangle([0,0,w,56],fill=colB); d.rectangle([0,h-56,w,h],fill=colB)
    for x0 in (40, 552):
        d.text((x0,96),brand,font=font('dejavu/DejaVuSerif-Bold.ttf',40),fill=(250,240,220))
        d.text((x0,160),product,font=font('dejavu/DejaVuSans-Bold.ttf',96),fill=(255,250,235))
        d.text((x0,290),sub,font=font('liberation/LiberationSans-Regular.ttf',26),fill=(240,225,200))
    d.text((300,380),'400g e',font=font('liberation/LiberationSans-Regular.ttf',24),fill=(240,225,200))
    for i in range(14): d.line([(900+i*6,330),(900+i*6,420)],fill=(20,20,20),width=3 if i%3 else 1)
    age(im,0.25,0.05).save(f'{OUT}/{name}.png')
tin('Tin_Soup','HARROW & SONS','TOMATO','CONDENSED SOUP  ·  ADD WATER',(150,28,24),(220,190,120))
tin('Tin_Beans','HARROW & SONS','BEANS','IN TOMATO SAUCE',(28,70,120),(230,200,90))

# Torn notebook page (top side of the note). Handwriting is only suggested; the note UI shows the text.
w,h=512,720; im=Image.new('RGB',(w,h),(236,232,218)); d=ImageDraw.Draw(im)
for y in range(90,h,30): d.line([(0,y),(w,y)],fill=(150,170,200),width=2)
d.line([(64,0),(64,h)],fill=(200,120,120),width=2)
hand=font('liberation/LiberationMono-BoldItalic.ttf',26)
lines=['water x6','tins (soup, beans)','bleach','cable ties - the strong','batteries AA','','fix the lock on the','back room','move the car']
for i,t in enumerate(lines):
    if t: d.text((78+rng.integers(-3,4),62+30*(i+1)+rng.integers(-2,3)),t,font=hand,fill=(35,40,70))
im=age(im,0.12,0.03)
a=Image.new('L',(w,h),255); da=ImageDraw.Draw(a)  # torn top edge
pts=[(0,0)]+[(x,int(10+8*np.sin(x*0.13)+rng.integers(0,10))) for x in range(0,w+8,8)]+[(w,0)]
da.polygon(pts,fill=0); im.putalpha(a); im.save(f'{OUT}/Note_Page.png')

# Local newspaper front page (fictional paper), folded in half: texture covers the visible half.
w,h=768,1024; im=Image.new('RGB',(w,h),(222,216,198)); d=ImageDraw.Draw(im)
d.text((30,24),'The Valley Advertiser',font=font('dejavu/DejaVuSerif-Bold.ttf',54),fill=(25,25,25))
d.line([(30,110),(w-30,110)],fill=(30,30,30),width=3); d.text((30,118),'FREE  ·  THURSDAY  ·  SERVING THE UPPER VALLEY SINCE 1931',font=font('liberation/LiberationSans-Regular.ttf',18),fill=(40,40,40))
d.line([(30,146),(w-30,146)],fill=(30,30,30),width=1)
d.text((30,165),'QUARRY PLAN BACK',font=font('dejavu/DejaVuSans-Bold.ttf',58),fill=(20,20,20))
d.text((30,232),'BEFORE COUNCIL',font=font('dejavu/DejaVuSans-Bold.ttf',58),fill=(20,20,20))
d.rectangle([30,315,450,640],fill=(120,118,110))
ph=Image.open('/tmp/work/np.jpg').convert('L').point(lambda v:int(40+v*0.7)).convert('RGB'); im.paste(ph,(30,315))
small=font('liberation/LiberationSans-Regular.ttf',13)
def col(x,y0,y1,wd):
    y=y0
    while y<y1:
        n=int(wd*(0.75+0.25*rng.random())); d.line([(x,y+6),(x+n,y+6)],fill=(70,70,70),width=4); y+=13
col(30,655,1000,420); col(470,420,1000,270)
d.text((470,315),'Bus route cut',font=font('dejavu/DejaVuSerif-Bold.ttf',28),fill=(25,25,25))
d.text((470,352),'Page 5',font=small,fill=(40,40,40)); d.text((470,375),'Lost dog found',font=font('dejavu/DejaVuSerif-Bold.ttf',28),fill=(25,25,25))
age(im,0.3,0.05).filter(ImageFilter.GaussianBlur(0.5)).save(f'{OUT}/Newspaper.jpg',quality=90)
print('ok')
