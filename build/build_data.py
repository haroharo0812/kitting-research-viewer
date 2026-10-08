# -*- coding: utf-8 -*-
"""windows-kitting-spec-sheets の HTML 3 冊を読み、ビューアー用の research-data.json を作る。

使い方:
    python build/build_data.py [調査結果フォルダー] [出力 JSON]
既定:
    ../windows-kitting-spec-sheets → src/KittingViewer.App/Data/research-data.json
"""
import json
import os
import re
import sys
from html.parser import HTMLParser

HERE = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SRC_DIR = sys.argv[1] if len(sys.argv) > 1 else os.path.join(HERE, '..', 'windows-kitting-spec-sheets')
OUT = sys.argv[2] if len(sys.argv) > 2 else os.path.join(HERE, 'src', 'KittingViewer.App', 'Data', 'research-data.json')

SPEC = os.path.join(SRC_DIR, '01_technical_spec.html')
PARAM = os.path.join(SRC_DIR, '02_parameter_sheet.html')
SOURCE = os.path.join(SRC_DIR, '03_source_list.html')
INDEX = os.path.join(SRC_DIR, 'index.html')

INLINE = {'strong', 'b', 'em', 'i', 'code', 'a', 'span', 'br'}
BR = '\u000b'   # 段落内改行のしるし（描画側で改行に戻す）


# ============================ 技術仕様書 ============================
class SpecParser(HTMLParser):
    """01_technical_spec.html を章・ブロックへ分解する。"""

    def __init__(self):
        super().__init__(convert_charrefs=True)
        self.blocks = []
        self.stack = []
        self.mode = None
        self.runs = []
        self.fmt = {'b': 0, 'code': 0, 'i': 0}
        self.lists = []
        self.tbl = None
        self.row = None
        self.cell = None
        self.box = None
        self.skip = 0
        self.in_meta = False
        self.meta_rows = []
        self.in_h1 = False
        self.cur_id = ''

    # ---- ラン ----
    def flush(self):
        out = []
        for r in self.runs:
            if r['t'] == '':
                continue
            if out and out[-1]['b'] == r['b'] and out[-1]['c'] == r['c']:
                out[-1]['t'] += r['t']
            else:
                out.append(dict(r))
        self.runs = []
        return [r for r in out if r['t'].strip() or r['t'] == ' ']

    def add(self, text):
        if self.skip or self.in_h1:
            return
        if self.mode is None and not self.lists and self.cell is None:
            return
        t = re.sub(r'[ \t\r\n]+', ' ', text)
        if not t.strip() and not self.runs:
            return
        self.runs.append({'t': t, 'b': self.fmt['b'] > 0, 'c': self.fmt['code'] > 0})

    def handle_data(self, data):
        self.add(data)

    # ---- 開始タグ ----
    def handle_starttag(self, tag, attrs):
        a = dict(attrs)
        cls = a.get('class', '').split()
        self.stack.append((tag, a))

        if self.skip:
            if tag in ('div', 'nav', 'table', 'ol', 'ul'):
                self.skip += 1
            return
        if tag == 'nav' or (tag == 'div' and 'toc' in cls) or tag == 'footer':
            self.skip = 1
            return
        if tag == 'div' and 'docmeta' in cls:
            self.in_meta = True
            return
        if tag == 'h1':
            self.in_h1 = True
            return

        if self.in_meta:
            if tag == 'tr':
                self.row = []
            elif tag in ('th', 'td'):
                self.cell = True
                self.runs = []
            elif tag in INLINE:
                self.inline_start(tag, a)
            return

        if tag in ('h2', 'h3', 'h4'):
            self.mode = tag
            self.cur_id = a.get('id', '')
            self.runs = []
        elif tag == 'p':
            self.mode = 'tag' if 'tag' in cls else 'p'
            self.runs = []
        elif tag in ('ul', 'ol'):
            self.lists.append({'ordered': tag == 'ol', 'items': []})
        elif tag == 'li':
            self.mode = 'li'
            self.runs = []
        elif tag == 'div' and ('note' in cls or 'warn' in cls):
            self.box = {'kind': 'warn' if 'warn' in cls else 'note', 'blocks': []}
        elif tag == 'table':
            self.tbl = {'kind': 'table', 'head': [], 'rows': [], 'widths': []}
        elif tag == 'tr':
            self.row = []
        elif tag in ('th', 'td'):
            self.cell = {'head': tag == 'th', 'span': int(a.get('colspan', 1) or 1)}
            if self.tbl is not None and tag == 'th':
                m = re.search(r'width:\s*(\d+)px', a.get('style', ''))
                self.tbl['widths'].append(int(m.group(1)) if m else 0)
            self.runs = []
        elif tag in INLINE:
            self.inline_start(tag, a)

    def inline_start(self, tag, a):
        if tag in ('strong', 'b'):
            self.fmt['b'] += 1
        elif tag in ('em', 'i'):
            self.fmt['i'] += 1
        elif tag == 'code':
            self.fmt['code'] += 1
        elif tag == 'br':
            self.runs.append({'t': BR, 'b': False, 'c': False})
        elif tag == 'span' and 'tag' in a.get('class', '').split():
            self.runs.append({'t': '［', 'b': True, 'c': False})

    # ---- 終了タグ ----
    def handle_endtag(self, tag):
        while self.stack and self.stack[-1][0] != tag:
            self.stack.pop()
        a = self.stack.pop()[1] if self.stack else {}
        cls = a.get('class', '').split()

        if self.skip:
            if tag in ('div', 'nav', 'table', 'ol', 'ul', 'footer'):
                self.skip -= 1
            return
        if tag == 'h1':
            self.in_h1 = False
            return

        if self.in_meta:
            if tag in ('th', 'td'):
                self.cell = None
                self.row.append(self.flush())
            elif tag == 'tr':
                self.meta_rows.append(self.row)
                self.row = None
            elif tag == 'div':
                self.in_meta = False
            elif tag in ('strong', 'b'):
                self.fmt['b'] = max(0, self.fmt['b'] - 1)
            elif tag == 'code':
                self.fmt['code'] = max(0, self.fmt['code'] - 1)
            elif tag == 'span' and 'tag' in cls:
                self.runs.append({'t': '］', 'b': True, 'c': False})
            return

        if tag in ('strong', 'b'):
            self.fmt['b'] = max(0, self.fmt['b'] - 1)
            return
        if tag == 'code':
            self.fmt['code'] = max(0, self.fmt['code'] - 1)
            return
        if tag in ('em', 'i'):
            self.fmt['i'] = max(0, self.fmt['i'] - 1)
            return
        if tag == 'span':
            if 'tag' in cls:
                self.runs.append({'t': '］', 'b': True, 'c': False})
            return

        if tag in ('h2', 'h3', 'h4'):
            kind = {'h2': 'chapter', 'h3': 'h3', 'h4': 'h4'}[tag]
            self.emit({'kind': kind, 'runs': self.flush(), 'anchor': self.cur_id})
            self.mode = None
        elif tag == 'p':
            runs = self.flush()
            if runs:
                self.emit({'kind': 'tagline' if self.mode == 'tag' else 'p', 'runs': runs})
            self.mode = None
        elif tag == 'li':
            runs = self.flush()
            if self.lists and runs:
                self.lists[-1]['items'].append(runs)
            self.mode = None
        elif tag in ('ul', 'ol'):
            if self.lists:
                lst = self.lists.pop()
                if lst['items']:
                    self.emit({'kind': 'list', 'ordered': lst['ordered'], 'items': lst['items']})
        elif tag in ('th', 'td'):
            if self.cell is not None and self.row is not None:
                self.cell['runs'] = self.flush()
                self.row.append(self.cell)
                self.cell = None
        elif tag == 'tr':
            if self.row is not None and self.tbl is not None:
                if self.row and all(c.get('head') for c in self.row):
                    self.tbl['head'].append(self.row)
                else:
                    self.tbl['rows'].append(self.row)
            self.row = None
        elif tag == 'table':
            if self.tbl is not None:
                self.emit(self.tbl)
                self.tbl = None
        elif tag == 'div':
            if self.box is not None:
                box, self.box = self.box, None
                self.blocks.append(box)

    def emit(self, blk):
        if self.box is not None:
            self.box['blocks'].append(blk)
        else:
            self.blocks.append(blk)


def runs_text(runs):
    return ''.join(r['t'] for r in runs).replace(BR, ' ').strip()


def parse_spec():
    p = SpecParser()
    p.feed(open(SPEC, encoding='utf-8').read())

    meta = []
    for row in p.meta_rows:
        if len(row) >= 2:
            meta.append({'key': runs_text(row[0]), 'value': runs_text(row[1])})

    chapters = []
    cur = None
    for b in p.blocks:
        if b['kind'] == 'chapter':
            title = runs_text(b['runs'])
            m = re.match(r'^第(\d+)章[　 ]*(.*)$', title)
            cur = {
                'no': int(m.group(1)) if m else len(chapters) + 1,
                'anchor': b.get('anchor', ''),
                'title': title,
                'shortTitle': m.group(2) if m else title,
                'blocks': [],
            }
            chapters.append(cur)
        elif cur is not None:
            cur['blocks'].append(b)
    return meta, chapters


# ============================ 表からの取り出し ============================
class TableParser(HTMLParser):
    """table.tbl の行をセルのテキストとリンクで取り出す。"""

    def __init__(self):
        super().__init__(convert_charrefs=True)
        self.tables, self.cur, self.row, self.cell = [], None, None, None
        self.cls = ''

    def handle_starttag(self, tag, attrs):
        a = dict(attrs)
        if tag == 'table':
            self.cur = {'rows': []} if 'tbl' in a.get('class', '').split() else None
        elif tag == 'tr' and self.cur is not None:
            self.row, self.cls = [], a.get('class', '')
        elif tag in ('td', 'th') and self.cur is not None:
            self.cell = {'txt': [], 'head': tag == 'th', 'href': None}
        elif tag == 'a' and self.cell is not None:
            self.cell['href'] = a.get('href')
        elif tag == 'br' and self.cell is not None:
            self.cell['txt'].append(' ')

    def handle_endtag(self, tag):
        if tag in ('td', 'th') and self.cell is not None and self.row is not None:
            txt = re.sub(r'\s+', ' ', ''.join(self.cell['txt'])).strip()
            self.row.append({'t': txt, 'head': self.cell['head'], 'href': self.cell['href']})
            self.cell = None
        elif tag == 'tr' and self.cur is not None and self.row is not None:
            self.cur['rows'].append({'cells': self.row, 'cls': self.cls})
            self.row = None
        elif tag == 'table':
            if self.cur is not None:
                self.tables.append(self.cur)
            self.cur = None

    def handle_data(self, data):
        if self.cell is not None:
            self.cell['txt'].append(data)


def tables_of(path):
    p = TableParser()
    p.feed(open(path, encoding='utf-8').read())
    return p.tables


GROUP_RE = re.compile(r'^([A-Z]{3})｜(.+?)（(\d+) 件）$')
FLAGS = ('変更不可', '未確認', '非サポート')


def parse_params():
    rows = max(tables_of(PARAM), key=lambda t: len(t['rows']))['rows']
    params, groups, cur = [], [], None
    for r in rows:
        c = r['cells']
        m = GROUP_RE.match(c[0]['t']) if c else None
        if r['cls'] == 'grp' or (len(c) == 1 and m):
            if m:
                cur = {'code': m.group(1), 'name': m.group(2), 'count': int(m.group(3))}
                groups.append(cur)
            continue
        if len(c) < 7 or c[0]['head'] or not re.match(r'^[A-Z]{3}-\d{3}$', c[0]['t']):
            continue
        body = ' '.join(x['t'] for x in c[1:])
        params.append({
            'no': len(params) + 1,
            'group': c[0]['t'][:3],
            'groupName': cur['name'] if cur else '',
            'id': c[0]['t'],
            'name': c[1]['t'],
            'default': c[2]['t'],
            'range': c[3]['t'],
            'unit': c[4]['t'],
            'scope': c[5]['t'],
            'sourceIds': [s.strip() for s in re.split(r'[／/]', c[6]['t']) if s.strip() and s.strip() != '—'],
            'flags': [f for f in FLAGS if f in body],
        })
    return params, groups


def parse_sources():
    out = []
    for t in tables_of(SOURCE):
        for r in t['rows']:
            c = r['cells']
            if len(c) >= 5 and re.match(r'^S-\d{2}$', c[0]['t']):
                body = c[4]['t']
                head = body.split(' ')[0]
                out.append({
                    'id': c[0]['t'],
                    'title': c[1]['t'],
                    'updated': c[2]['t'],
                    'how': c[3]['t'],
                    'url': c[4]['href'] or '',
                    'reference': body[len(head):].strip(),
                })
    return out


def parse_group_summary():
    info = {}
    for t in tables_of(INDEX):
        for r in t['rows']:
            c = r['cells']
            if len(c) == 4 and re.match(r'^[A-Z]{3}$', c[0]['t']):
                info[c[0]['t']] = {'target': c[1]['t'], 'desc': c[3]['t']}
    return info


# ============================ 出力 ============================
def main():
    meta, chapters = parse_spec()
    params, groups = parse_params()
    sources = parse_sources()
    ginfo = parse_group_summary()
    for g in groups:
        g['target'] = ginfo.get(g['code'], {}).get('target', g['name'])
        g['description'] = ginfo.get(g['code'], {}).get('desc', '')

    data = {
        'title': 'Windows OS 端末（パソコン）キッティング方式 調査結果',
        'documents': [
            {'no': 'WKT-SPEC-2026-01', 'name': '第I編 技術仕様書', 'detail': f'全 {len(chapters)} 章'},
            {'no': 'WKT-PARAM-2026-01', 'name': '第II編 パラメータシート', 'detail': f'{len(groups)} 区分・{len(params)} パラメータ'},
            {'no': 'WKT-SRC-2026-01', 'name': '別冊 出典一覧表', 'detail': f'{len(sources)} 件'},
        ],
        'meta': meta,
        'groups': groups,
        'chapters': chapters,
        'params': params,
        'sources': sources,
        'generatedFrom': os.path.basename(os.path.abspath(SRC_DIR)),
        'referenceDate': '2026-09-19',
    }

    os.makedirs(os.path.dirname(OUT), exist_ok=True)
    with open(OUT, 'w', encoding='utf-8') as f:
        json.dump(data, f, ensure_ascii=False, separators=(',', ':'))

    nblocks = sum(len(c['blocks']) for c in data['chapters'])
    ntables = sum(1 for c in data['chapters'] for b in c['blocks'] if b['kind'] == 'table')
    print(f'chapters={len(chapters)} blocks={nblocks} tables={ntables} '
          f'params={len(params)} groups={len(groups)} sources={len(sources)} '
          f'flags={sum(1 for p in params if p["flags"])}')
    print('out=', OUT, os.path.getsize(OUT) // 1024, 'KB')
    missing = sorted({s for p in params for s in p['sourceIds']} - {s['id'] for s in sources})
    print('未解決の出典ID:', missing if missing else 'なし')


if __name__ == '__main__':
    main()
