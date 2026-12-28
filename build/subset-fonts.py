"""Rebuild the embedded Chinese subset using fontTools and the unpacked RHR-CN 0.990 release."""
import argparse
import hashlib
from pathlib import Path
import re
import shutil

from fontTools import subset
from fontTools.ttLib import TTFont, newTable
from fontTools.pens.recordingPen import DecomposingRecordingPen

parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument("source", type=Path, help="Directory with the original two TTFs and LICENSE.txt")
work = parser.parse_args().source
base = Path(__file__).resolve().parents[1]
expected = {
    "Medium": "b2ec1727fbc04b70255db6cb71be0eca3b7a7167ef11655059c5576cc920143f",
    "Bold": "f713907a21a10701cd68a7ce3e345ccdce46c789e1809d65ace54e095d7107c3",
}
dest=base/'src/UI/Fonts'
dest.mkdir(exist_ok=True)
license=(work/'LICENSE.txt').read_text('utf-8-sig')
assert 'Cyano Hao' in license and 'Adobe' in license and 'SIL OPEN FONT LICENSE Version 1.1' in license
shutil.copyfile(work/'LICENSE.txt',dest/'OFL.txt')
src='澄栏澄欄简体中文繁體中文香港台灣粵語澳門'
for line in (base/'src/UI/Languages.txt').read_text('utf-8-sig').splitlines():
    if line and not line.startswith('#'): src+=''.join(line.split('|')[1:5])
chars=set(ord(c) for c in re.findall('[\u3400-\u9fff，。！？、（）「」《》【】：；…]',src))
# Keep Latin labels, numbers and punctuation in the same face as the Chinese UI.
chars.update(range(32, 127))
chars.add(ord('·'))
for face,weight in [('Medium',500),('Bold',700)]:
    path=work/('ResourceHanRoundedCN-'+face+'.ttf')
    if hashlib.sha256(path.read_bytes()).hexdigest()!=expected[face]:
        raise ValueError('Unexpected Resource Han Rounded source: '+face)
    font=TTFont(path)
    original=TTFont(path)
    assert font['OS/2'].usWeightClass==weight
    assert font['name'].getDebugName(5)=='0.990'
    missing=chars-set(font.getBestCmap())
    if missing:
        raise ValueError('Uncovered UI characters: '+str(sorted(missing)))
    options=subset.Options()
    options.name_IDs=['*']
    options.name_languages=['*']
    options.name_legacy=True
    options.layout_features=[]
    sub=subset.Subsetter(options=options)
    sub.populate(unicodes=sorted(chars))
    sub.subset(font)
    # Use grayscale smoothing on both axes for these unhinted outlines.
    font['gasp']=newTable('gasp')
    font['gasp'].gaspRange={0xffff:0x000a}
    family='ClearBar Rounded'
    names={1:family,2:face,3:'ClearBar-Rounded-0990-'+face,4:family+' '+face,6:'ClearBarRounded-'+face,16:family,17:face}
    for rec in font['name'].names:
        if rec.nameID in names:rec.string=names[rec.nameID].encode(rec.getEncoding())
    destfile=dest/(face+'.ttf')
    font.recalcTimestamp=False
    font.save(destfile)
    reduced=TTFont(destfile)
    assert reduced['OS/2'].usWeightClass==weight
    assert set(reduced.getBestCmap())==chars-missing
    a,b=original.getGlyphSet(),reduced.getGlyphSet()
    for cp in chars-missing:
        def shape(face,gs):
            g=gs[face.getBestCmap()[cp]]
            pen=DecomposingRecordingPen(gs)
            g.draw(pen)
            return g.width,pen.value
        assert shape(original,a)==shape(reduced,b),hex(cp)
    print(face,'matched glyphs',len(chars-missing),'bytes',destfile.stat().st_size)
