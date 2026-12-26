"""Create the bundled, fixed-weight Chinese chat font. See Models/OFL.txt."""
from pathlib import Path
import re
import sys
root=Path(__file__).resolve().parents[1]
sys.path.insert(0,str(root/'Tools/fonttools-lib'))
from fontTools import subset
from fontTools.ttLib import TTFont
from fontTools.varLib.instancer import instantiateVariableFont

module=root/'UnityProject/Assets/HotFix/BusinessLogic/DigitalHuman'
source=''.join(p.read_text(encoding='utf8') for p in module.rglob('*.cs'))
characters=set(re.findall(r'[\u4e00-\u9fff，。•、°]',source))
characters.update(chr(i) for i in range(32,127))
font=TTFont(root/'Models/NotoSansSC.ttf')
sub=subset.Subsetter()
sub.populate(unicodes=set(font.getBestCmap()))
sub.subset(font)
instantiateVariableFont(font,{'wght':500},inplace=True)
names=font['name']
for rec in names.names:
    new={1:'Prism UI',2:'Regular',4:'Prism UI Regular',6:'PrismUI-Regular'}.get(rec.nameID)
    if new: rec.string=new.encode(rec.getEncoding())
font.save(module/'_Art/PrismUI.ttf')
print('UI glyphs',len(font.getBestCmap()),'missing',characters-set(map(chr,font.getBestCmap())))


