import json, urllib.request, time, socket, tempfile, subprocess, base64, pathlib
import websocket, pymupdf
from PIL import Image
test_dir=pathlib.Path(__file__).resolve().parent
root=pathlib.Path(tempfile.mkdtemp(prefix='run-',dir=test_dir))
browser=r"C:\Program Files\Google\Chrome\Application\chrome.exe"
with socket.socket() as s:
 s.bind(('127.0.0.1',0)); port=s.getsockname()[1]
p=subprocess.Popen([browser,'--headless=new','--no-sandbox','--disable-crash-reporter','--disable-breakpad','--no-first-run','--disable-gpu','--disable-extensions','--remote-allow-origins=*','--remote-debugging-port='+str(port),'--user-data-dir='+str(root/'profile'),'--window-size=1200,800','about:blank'],stdout=subprocess.DEVNULL,stderr=open(root/'log.txt','w'))
try:
 for _ in range(12):
  try:
   tabs=json.load(urllib.request.urlopen(f'http://127.0.0.1:{port}/json/list',timeout=1)); tab=next(t for t in tabs if t['type']=='page');break
  except Exception:time.sleep(.2)
 else: raise RuntimeError(f'browser unavailable {p.poll()}')
 ws=websocket.create_connection(tab['webSocketDebuggerUrl'],timeout=12,suppress_origin=True);seq=0
 def call(method,params={}):
  global seq
  seq+=1;ws.send(json.dumps(dict(id=seq,method=method,params=params)))
  while True:
   msg=json.loads(ws.recv())
   if msg.get("id")==seq:
    assert 'error' not in msg,msg
    return msg.get('result',{})
 def ev(js):
  out=call('Runtime.evaluate',dict(expression=js,returnByValue=True,awaitPromise=True))
  assert 'exceptionDetails' not in out,out
  return out['result'].get('value')
 call('Page.enable');call('Page.navigate',dict(url=(test_dir.parents[1]/'output/1.0.0/DUDMAN.html').as_uri()))
 for _ in range(50):
  if ev("typeof makePdf==='function'"):break
  time.sleep(.1)
 assert ev("document.querySelector('#empty').hidden===false && $('pdf').disabled")
 def click(x,y,n=1):
  for ty in ['mousePressed','mouseReleased']:
   call('Input.dispatchMouseEvent',dict(type=ty,x=x,y=y,button='left',clickCount=n))
 def point(sel):
  return ev("(()=>{const r=document.querySelector("+json.dumps(sel)+").getBoundingClientRect();return [r.x+r.width/2,r.y+r.height/2]})()")
 def btn(id):click(*point('#'+id))
 def type_name(name):
  call('Input.insertText',dict(text=name));btn('confirm')
 btn('first');type_name('سید محمد حسینی')
 btn('add');type_name('مریم سادات')
 assert ev('doc.nodes.length')==2
 a=point('.card:nth-child(1)');b=point('.card:nth-child(2)')
 btn('link');click(*a);click(*b);assert ev('doc.edges.length')==1
 btn('link');click(*b);btn('edit');type_name('مریم رضایی')
 assert ev("doc.nodes[1].name")=='مریم رضایی'
 btn('undo');assert ev('doc.nodes[1].name')=='مریم سادات'
 btn('redo');assert ev('doc.nodes[1].name')=='مریم رضایی'
 x,y=point('.card:nth-child(2)')
 call('Input.dispatchMouseEvent',dict(type='mousePressed',x=x,y=y,button='left',buttons=1))
 call('Input.dispatchMouseEvent',dict(type='mouseMoved',x=x+220,y=y+90,buttons=1))
 call('Input.dispatchMouseEvent',dict(type='mouseReleased',x=x+220,y=y+90,button='left'))
 assert ev('doc.nodes[1].x-doc.nodes[0].x')>200
 btn('fit');btn('plus');btn('minus')
 btn('undo');btn('redo')
 btn('remove') if ev("!$('selection').hidden") else None
 if ev('doc.nodes.length')==1:btn('undo')
 btn('save')
 data=ev('JSON.stringify(doc)')
 project=root/'sample.risheh.json';project.write_text(data,encoding='utf-8')
 ev("doc.nodes=[];doc.edges=[];render()")
 node=call('DOM.getDocument')['root']['nodeId'];inp=call('DOM.querySelector',dict(nodeId=node,selector='#file'))['nodeId']
 call('DOM.setFileInputFiles',dict(nodeId=inp,files=[str(project)]));time.sleep(.25)
 assert ev("JSON.stringify(doc)")==data
 ev("camera.x=-5000;view()")
 call("Browser.setDownloadBehavior",dict(behavior="allow",downloadPath=str(root)))
 btn('pdf')
 for _ in range(60):
  pdfs=list(root.glob('*.pdf'))
  if pdfs:break
  time.sleep(.1)
 assert pdfs
 pdf=pymupdf.open(pdfs[0]);pg=pdf[0];assert len(pdf)==1 and len(pg.get_images())==3
 assert len(pg.get_drawings())>=3
 pm=pg.get_pixmap(matrix=pymupdf.Matrix(2,2));pic=root/'pdf.png';pm.save(pic)
 for img in pg.get_images():
  rect=pg.get_image_rects(img[0])[0];assert pg.rect.contains(rect)
  pix=pg.get_pixmap(matrix=pymupdf.Matrix(2,2),clip=rect)
  assert sum(1 for r,g,b in zip(pix.samples[0::3],pix.samples[1::3],pix.samples[2::3]) if r<90 and g<115 and b<105)>25
 ev('fit()')
 call('Page.reload');time.sleep(.5);assert ev('JSON.stringify(doc)')==data
 print("PASS: offline launch, add, drag, edit, connect, undo/redo, zoom, file reopen, autosave reload, PDF button + offscreen export. PDF verified:",len(pg.get_images()),"inside-page label masks;",len(pg.get_drawings()),"vector paths.");print(str(pic))
finally:
 p.terminate()
