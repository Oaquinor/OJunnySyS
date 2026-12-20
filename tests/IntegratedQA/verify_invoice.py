import re,sys
from pypdf import PdfReader
pages=PdfReader(sys.argv[1]).pages
assert len(pages)>1
seen=[]
for page in pages:
 text=page.extract_text()
 assert 'ARTÍCULO CANT. PRECIO IMPUESTO TOTAL' in text
 assert abs(float(page.mediabox.width)*25.4/72-210)<1 and abs(float(page.mediabox.height)*25.4/72-297)<1
 a=re.findall(r'ITEM(\d{3})',text)
 assert a and a==re.findall(r'FIN(\d{3})',text) and len(a)==text.count('RD$2.95')
 seen.extend(a)
assert sorted(seen)==[f'{i:03}' for i in range(1,76)]
assert 'Factura de venta' in pages[0].extract_text()
assert all(x in text for x in ['187.50','33.75','221.25'])
print(len(pages),len(seen),'A4 OK')
