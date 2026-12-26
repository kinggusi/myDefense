"""Build the original Wakjeo HUD subset, without borrowing other fonts.
Requires Node.js, Python 3, fonttools 4.69.1 and skia-pathops 0.9.2.
Place the approved lettering.js next to this script and run python build_font.py.
"""
from pathlib import Path
from xml.etree import ElementTree as ET
import json
import re
import subprocess
import sys

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE / 'vendor'))
import pathops
from fontTools.fontBuilder import FontBuilder
from fontTools.misc.transform import Transform
from fontTools.pens.transformPen import TransformPen
from fontTools.pens.ttGlyphPen import TTGlyphPen
from fontTools.svgLib.path import parse_path
from fontTools.ttLib import TTFont

ASCENT = 880
DESCENT = -120
CHARS = '왹져납치웨이브생체변강화해왕성0123456789'
HUD_COPY = """미스틱 증강 한 명을 고르세요. 시간 종료 시 1번 자동 선택 초 선택 보유 골드 G
아스트로노바 디아드 메카론 퍼펫티어 군단 귀환 네리온 볼타 베노크 브레인코어 타이탄골렘 봄비 프로스
의식의 절단 집중 포격 군단 조종 귀환 조종 약점 해석 연쇄 번개 독성 전염 궤도 칼날 지진 충격파 연쇄 기폭 빙결 파쇄 중력 지배
후보 리롤 무료 회 남음 유료 횟수 소진 부족 필요 6종부터 가능 선택 요청을 처리하고 있어요 후보를 불러오고 있어요 · 0123456789,.
카드 장 중 하나 첫 번째 후 선택하세요
신화 해금 정보 미수신 합성 보류 신화 합성에 해금 3종 필요 현재
플레임 트윈블레이드 골렘 캐논 사이오닉 크레센트 가디언 알케미 크리스탈 섀도우 피닉스 트리톤 오키드 솔라 마그몬 에코 크로니 유포 루나 젤리 허니 버블리 스파키 리프리 락키 플레리 실리 윈디
무료 선택 증강 남은 시간 종료 시 첫 번째 카드로 자동 선택됩니다 보유 골드 선택 완료 대기 중 미스틱 중 하나를 선택해주세요 다시 뽑기"""
HUD_COPY += ' WAVE 전투 강화 달잠 비단 봉합 일광 집속 염동 충돌 관통 포탄 인젝터 잠김 미해금'
# Append only, so that older glyphs retain their original indexes.
CHARS = ''.join(dict.fromkeys(CHARS + ''.join(HUD_COPY.split()).replace(',', '')))
assert CHARS[0] == '\uC679' and CHARS[0] != '\uC65D'
source = """global.window={};require('./lettering.js');
const list=Array.from(process.argv[1], c=>[c,window.letters(c,100)]);
process.stdout.write(JSON.stringify(list));"""
data = json.loads(subprocess.check_output(['node', '-e', source, CHARS], cwd=HERE))
# Width in reference units. Include the tracking removed at the end of a single SVG.
def components(node, matrix):
    for name,args in re.findall(r'(translate|scale)\((.*?)\)',node.get('transform', '')):
        nums = [float(x) for x in args.split()]
        matrix = getattr(matrix, name)(*nums)
    tag = node.tag.split('}')[-1]
    if tag in ('g','svg'):
        for child in node:
            yield from components(child,matrix)
        return
    if tag == 'rect':
        x,y,w,h = (node.get(k) for k in ('x','y','width','height'))
        d = f'M{x} {y}h{w}v{h}h-{w}Z'
    else:
        assert tag == 'path', tag
        d = node.get('d')
    shape = pathops.Path()
    parse_path(d,TransformPen(shape.getPen(),matrix))
    if node.get('fill-rule') == 'evenodd':
        shape.fillType = pathops.FillType.EVEN_ODD
    yield pathops.simplify(shape,clockwise=True)

glyphs, metrics, cmap = {}, {}, {}

def add(char, root, advance):
    name = ('.notdef' if not char else 'space' if char == ' ' else 'uni%04X' % ord(char))
    if char:
        cmap[ord(char)] = name
    matrix = Transform(10,0,0,-10,0,ASCENT)
    joined = pathops.Path()
    for shape in components(root,matrix):
        joined = pathops.op(joined,shape,pathops.PathOp.UNION,clockwise=True)
    pen = TTGlyphPen(None)
    joined.draw(pen)
    glyph = pen.glyph()
    glyph.recalcBounds(None)
    glyphs[name] = glyph
    metrics[name] = (round(advance*10),glyph.xMin)
    if char and char!=' ':
        assert glyph.numberOfContours>0 and glyph.xMin>=0 and glyph.xMax<=metrics[name][0]
        assert DESCENT<=glyph.yMin<glyph.yMax<=ASCENT

add('',ET.fromstring('<path fill-rule="evenodd" d="M4 6H74V94H4Z M14 16H64V84H14Z"/>'),78)
add(' ',ET.fromstring('<svg/>'),32)
# Compact comma for grouped currency amounts in the same weight as the digit strokes.
add(',',ET.fromstring('<path d="M4 72H25V85Q25 97 11 100H4L10 88H4Z"/>'),32)
for char,svg in data:
    root = ET.fromstring(svg)
    add(char,root,float(root.get('width'))+6)

fb = FontBuilder(1000,isTTF=True)
fb.setupGlyphOrder(list(glyphs))
fb.setupCharacterMap(cmap)
fb.setupGlyf(glyphs)
fb.setupHorizontalMetrics(metrics)
fb.setupHorizontalHeader(ascent=ASCENT,descent=DESCENT,lineGap=0)
fb.setupNameTable(dict(familyName='Wakjeo Display',styleName='Regular',
    uniqueFontIdentifier='WakjeoDisplay-Regular 1.010',fullName='Wakjeo Display Regular',
    psName='WakjeoDisplay-Regular',version='Version 1.010',
    description='Original battle display subset for Wakjeo Defense.'))
fb.setupOS2(sTypoAscender=ASCENT,sTypoDescender=DESCENT,sTypoLineGap=0,usWinAscent=ASCENT,
            usWinDescent=-DESCENT,fsType=0,usWeightClass=500,sCapHeight=840,sxHeight=840)
fb.setupPost()
fb.setupMaxp()
fb.font['head'].fontRevision = 1.01
fb.font['head'].created = fb.font['head'].modified = 3849379200
fb.font.recalcTimestamp=False
target = HERE / 'WakjeoDisplay.ttf'
fb.save(target)
with TTFont(target) as font:
    assert set(font.getBestCmap()) == set(map(ord,CHARS+' ,'))
    for label in ('왹져 납치','WAVE 79','전투 강화','생체변이','강화','해왕성','1,000',
                  '미스틱 증강','한 명을 고르세요. 시간 종료 시 1번 자동 선택',
                  '브레인코어', '후보 리롤   ·   1,000 G   ·   3회 남음'):
        print(label, sum(metrics[cmap[ord(c)]][0] for c in label)/1000, 'em')
    print(target.name, target.stat().st_size, 'bytes')
