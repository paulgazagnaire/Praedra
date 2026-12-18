# rebuild hand-roster-painted-preview.png: 9 cols, 2x cells 240x144, gap 8, office bg + 60% shade, option order
import sys
from PIL import Image
order=open('/tmp/pxcode/roster-order.txt').read().split()
old=Image.open('hand-roster-painted-preview.png').convert('RGBA')
bg=Image.open('img/leader-bg-hand-office.png').convert('RGBA')
sh=Image.new('RGBA',(120,72),(0,0,0,0))
for y in range(40,72):
    a=round(255*0.6*(y-40+0.5)/32)
    for x in range(120): sh.putpixel((x,y),(0,0,0,a))
base=Image.alpha_composite(bg,sh)
rows=(len(order)+8)//9
out=Image.new('RGBA',(2240,8+rows*152),old.getpixel((0,0)))
for i,s in enumerate(order):
    p=Image.open(f'img/leader-portrait-{s}.png').convert('RGBA')
    out.paste(Image.alpha_composite(base,p).resize((240,144),Image.NEAREST),(8+(i%9)*248,8+(i//9)*152))
out.save('hand-roster-painted-preview.png'); print(len(order),out.size)
