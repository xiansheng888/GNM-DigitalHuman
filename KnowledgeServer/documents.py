"""Convert local files into bounded passages with verifiable source locations."""
import re
from io import BytesIO

SUPPORTED = {'.docx','.xlsx','.pdf','.md','.txt'}
BOUNDARY = re.compile(r'^(?:第[零一二三四五六七八九十百千万\d]+[章节条]|[一二三四五六七八九十]+、|问题[：:]|Q\d*[:：])')


def table_line(header, row):
    return '；'.join(f'{h or f"第{i}列"}：{v or "（未填写）"}'
                    for i,(h,v) in enumerate(zip(header,row),1) if h or v)


def chunks(lines, title=''):
    # Do not cut across a page or a heading. Keep paragraph/line numbers.
    body = ''
    for loc, line in lines:
        line = re.sub(r'[ \t\u3000]+',' ',line).strip()
        if not line:
            continue
        if body and (len(body)+len(line)>360 or BOUNDARY.match(line)):
            yield start, title, body.strip()
            body = ''
        if not body:
            start = loc
        body += line+'\n'
        while len(body)>400:
            cut = max(body.rfind(mark,180,380) for mark in '。；！？\n')+1 or 360
            yield start,title,body[:cut].strip()
            body=body[max(0,cut-32):].strip()+'\n'
            start=loc
    if body.strip():
        yield start,title,body.strip()


def extract(ext, data, notices):
    stream = BytesIO(data)
    if ext == '.pdf':
        from pypdf import PdfReader
        pdf = PdfReader(stream)
        label=""
        for i,page in enumerate(pdf.pages,1):
            text=page.extract_text().strip()
            text=re.sub(r'^\d+\s*\n','',text)
            text=text.replace('\uf0d8','•')
            if i==1 and len(text)<120 and '有限公司' in text:
                label=' · '.join(text.splitlines())
            if re.match(r'目\s*录',text) and re.search(r'[.．…]{4,}',text):
                continue
            if len(text)<6:
                notices.append(f'第{i}页文字过少，待检查或 OCR')
                continue
            lines=[(f'第{i}页',s) for s in text.splitlines()]
            yield from chunks(lines,label)
        return
    if ext == '.docx':
        from docx import Document
        from docx.table import Table
        doc=Document(stream)
        if doc.inline_shapes:
            notices.append(f'{len(doc.inline_shapes)} 张内嵌图片未做 OCR')
        titles={}
        lines=[]
        section=''
        para=table=0
        for part in doc.iter_inner_content():
            if isinstance(part,Table):
                yield from chunks(lines,section)
                lines=[]
                table+=1
                for n,row in enumerate(part.rows,1):
                    cells=[cell.text.strip() for cell in row.cells]
                    if n==1:
                        head=cells
                    elif any(cells):
                        yield from chunks([(f'表{table} · 第{n}行',table_line(head,cells))],section)
                continue
            para+=1
            line=part.text.strip()
            style=part.style.name if part.style else ''
            if line and (style=='Title' or style.startswith('Heading ')):
                yield from chunks(lines,section)
                lines=[]
                level=0 if style=='Title' else int(style.split()[-1])
                titles={k:v for k,v in titles.items() if k<level}
                titles[level]=line
                section=' / '.join(titles.values())[:150]
            elif line:
                lines.append((f'第{para}段起',line))
        yield from chunks(lines,section)
        return
    if ext == '.xlsx':
        from openpyxl import load_workbook
        doc=load_workbook(stream,read_only=True,data_only=True)
        notices.append('首个非空行作表头，仅取已缓存的公式结果')
        try:
            for sheet in doc:
                if sheet.sheet_state!='visible':
                    continue
                header=None
                for n,values in enumerate(sheet.values,1):
                    cells=[str(v).strip() if v is not None else '' for v in values]
                    if not any(cells):
                        continue
                    if header is None:
                        header=cells
                        continue
                    yield from chunks([(f'第{n}行',table_line(header,cells))],sheet.title)
        finally:
            doc.close()
        return
    try:
        text=data.decode('utf-8-sig')
    except UnicodeDecodeError:
        text=data.decode('gb18030')
    lines=[]
    section=''
    header=None
    meta=False
    for i,raw in enumerate(text.splitlines(),1):
        line=raw.strip()
        loc=f'第{i}行起'
        if ext=='.md':
            if i==1 and line=='---':
                meta=True
                continue
            if meta:
                if line=='---':
                    meta=False
                continue
            if re.match(r'^#{1,6}\s',line):
                yield from chunks(lines,section)
                lines=[]
                section=line.lstrip('# ').strip()
                header=None
                continue
            if line.startswith('>') and ('[!' in line or re.search(r'[A-Za-z]:\\',line)):
                continue
            if re.match(r'^[-*] (源文件|返回索引|导入日期)[：:]',line):
                continue
            if line.startswith('|') and line.endswith('|'):
                if re.fullmatch(r'[\s|:-]+',line):
                    continue
                cells=[c.strip() for c in line[1:-1].split('|')]
                if header is None:
                    yield from chunks(lines,section)
                    lines=[]
                    header=cells
                else:
                    yield from chunks([(loc,table_line(header,cells))],section)
                continue
            header=None
        lines.append((loc,line))
    yield from chunks(lines,section)
