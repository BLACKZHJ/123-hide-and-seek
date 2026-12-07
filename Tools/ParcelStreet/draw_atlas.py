"""Rebuild the parcel street's shared, locally drawn material sheet with Pillow."""
from pathlib import Path
from random import Random
from PIL import Image, ImageDraw, ImageFont

out = Path(__file__).resolve().parents[2] / "Assets" / "ParcelStreet" / "StreetAtlas.png"
atlas = Image.new("RGB", (2048, 4096))
rng = Random(123)


def tile(index, color):
    image = Image.new("RGB", (512, 256), color)
    return image, ImageDraw.Draw(image)


def save(index, image):
    atlas.paste(image, (index % 4 * 512, index // 4 * 256))


def font(size, chinese=False):
    return ImageFont.truetype("msyhbd.ttc" if chinese else "bahnschrift.ttf", size)


def label(draw, xy, text, size, color, chinese=False):
    draw.text(xy, text, font=font(size, chinese), fill=color, anchor="lm")


signs = [
    ("青禾邮局", "QINGHE  /  PARCEL POST", "#13645d", "01"),
    ("朝夕商店", "MORNING  GENERAL STORE", "#af4f32", "02"),
    ("禾苗花房", "SEEDLING  FLOWER SHOP", "#566d3f", "03"),
    ("河岸修理", "RIVERSIDE  REPAIR", "#295773", "04"),
    ("南街粮油", "SOUTH STREET  GROCERY", "#9c6039", "05"),
    ("纸间书屋", "PAPER  BOOKS", "#615270", "06"),
    ("青禾配送站", "QINGHE  PARCEL DEPOT", "#155850", "07"),
    ("装卸货场", "LOADING  COURT", "#955636", "08"),
]
for i, (title, sub, bg, number) in enumerate(signs):
    im, d = tile(i, bg)
    d.rounded_rectangle((9, 12, 502, 242), radius=7, outline="#e1ce9e", width=3)
    label(d, (28, 50), "Q H    /    " + number, 27, "#f3ca7a")
    d.line((28, 77, 480, 77), fill="#d7c59e", width=2)
    label(d, (26, 139), title, 78 if len(title) == 5 else 86, "#fff0cf", True)
    label(d, (30, 213), sub, 28, "#f8dfb6")
    save(i, im)

# Storefronts have warm shelves behind cool reflections.
for i in range(3):
    im, d = tile(8+i, ["#446e70", "#576b62", "#4f6472"][i])
    for shelf in (102, 181, 238):
        for x in range(6, 510, 19):
            height = rng.randint(12, 47)
            d.rectangle((x, shelf-height, x+rng.randint(7,16), shelf), fill=rng.choice(
                ["#ac8460", "#cabd8f", "#838b71", "#66847f", "#b58f77"]))
        d.rectangle((0, shelf, 511, shelf+6), fill="#384d4b")
    for x in (40, 275, 421):
        d.polygon([(x,0),(x+42,0),(x-38,256),(x-80,256)], fill="#759293")
    for x in (0, 170, 340, 505):
        d.rectangle((x,0,x+7,256), fill="#314b48")
    d.rectangle((0,55,512,61), fill="#3e5755")
    save(8+i, im)

im, d = tile(11, "#99a6a1")
for y in range(0, 256, 12):
    d.rectangle((0,y,512,y+2), fill="#798a85")
    d.line((0,y+3,512,y+3), fill="#bac4bc")
label(d,(65,131),"QH   //   07",68,"#62796d")
save(11, im)

im, d = tile(12, "#ccd9d3")
for col in range(4):
    for row in range(2):
        x,y=col*128,row*128
        d.rectangle((x+4,y+3,x+125,y+124), fill="#437268")
        d.rectangle((x+8,y+8,x+121,y+120), fill="#77a69b")
        d.rectangle((x+89,y+53,x+112,y+60), fill="#284e4c")
        label(d,(x+16,y+27),f"{row*4+col+1:02d}",20,"#e8e0bc")
save(12, im)

im,d=tile(13,"#d1a171")
d.rectangle((230,0,281,256),fill="#b78b5d")
d.rectangle((306,51,458,164),fill="#eee6cd")
label(d,(314,76),"QH EXPRESS",21,"#3a493e")
for x in range(315,446,4):
    d.rectangle((x,95,x+rng.randint(1,3),142),fill="#35413b")
label(d,(28,198),"↑↑",50,"#694934",True)
save(13,im)

im,d=tile(14,"#ede6ca")
d.rounded_rectangle((9,12,503,243),radius=14,outline="#156760",width=10)
label(d,(27,75),"青禾速递",64,"#195f59",True)
label(d,(30,169),"QH  EXPRESS",52,"#345955")
d.polygon([(380,104),(440,104),(426,129),(365,129)],fill="#df894a")
save(14,im)

im,d=tile(15,"#64828a")
for x in range(0,512,64):
    d.rectangle((x+2,5,x+61,250),fill="#78949a")
    d.polygon([(x+4,9),(x+55,9),(x+6,94)],fill="#a0b3b1")
    d.rectangle((x+4,181,x+59,246),fill="#587578")
d.rectangle((0,123,512,132),fill="#ded4b8")
save(15,im)

palette = [
    "#505957","#d8ceba","#eee1c7","#c28a68","#739b8c","#b3a893","#354e4c","#406f69",
    "#f7ebcb","#d98a44","#ac6744","#93afa9","#b58b58","#cfad78","#98724f","#505b5c",
    "#719376","#517a5c","#98aa72","#435952","#39494b","#577777","#e5bc68","#d96637",
    "#6a8379","#938475","#d9bb9a","#45636a","#d4a974","#758a91","#aaac96","#715847",
]
for i,color in enumerate(palette,16):
    im,d=tile(i,color)
    # Fine grain in road, paving and plaster, visible when close to the surface.
    if i in (16,17,18,19,20,21,28,30):
        rgb=im.getpixel((0,0))
        for n in range(8500):
            drift=rng.randint(-15,14)
            d.point((rng.randrange(512),rng.randrange(256)),fill=tuple(max(0,min(255,v+drift)) for v in rgb))
    save(i,im)
for i, color in enumerate(["#27374c","#375371","#192637","#d4a17c","#f0c659","#526373",
                           "#d1bc9d","#242a32","#72889a","#754e3a"],48):
    im,d=tile(i,color)
    save(i,im)
atlas.save(out, optimize=True)
