import os, sys, subprocess, socket, time, http.client, urllib.parse, concurrent.futures
from pathlib import Path
from check_share import check, FIXTURES
os.chdir(Path(__file__).resolve().parent)
root=Path("shared").resolve()
if not all((root/name).is_file() and (root/name).read_bytes()==value for name,value in FIXTURES.items()):
    raise RuntimeError("Use check_share.py seed in an empty test directory first.")
with socket.socket() as probe:
    probe.bind(('127.0.0.1',0))
    port=probe.getsockname()[1]
(root/'.omitted').write_bytes(b'private')
(root/'hidden.txt').write_bytes(b'private')
subprocess.run(['attrib','+h',str(root/'hidden.txt')],check=True)
(root/'demo.dat').write_bytes(b'FILE'*1024*1024*4)
server=subprocess.Popen(['dotnet','ServerCheck/bin/Debug/net10.0-windows/ServerCheck.dll',str(root),str(port)],stdin=subprocess.PIPE,stdout=subprocess.PIPE,text=True)
def query(path,host=None):
    conn=http.client.HTTPConnection('127.0.0.1',port,timeout=8)
    try:
        conn.request('GET',path,headers={'Host':host} if host else {})
        reply=conn.getresponse()
        return reply.status,reply.read()
    finally:
        conn.close()
def line():
    result=server.stdout.readline().strip()
    assert result.startswith('http://127.0.0.1:'),result
    return result
def advance():
    server.stdin.write('\n')
    server.stdin.flush()
try:
    url=line()
    check(root,url)
    path=urllib.parse.urlsplit(url).path
    status,html=query(path)
    assert status==200 and all(name not in html for name in (b'.omitted',b'hidden.txt',b'linked-outside'))
    for n in ('.omitted','hidden.txt','linked-outside/marker.txt','%2E%2E/marker.txt','%2f','..%5cmarker.txt','empty.txt%3Adata','empty.txt.','%5c%5cserver'):
        code,data=query(path+n)
        assert code in (400,403,404), (n,code)
    assert query(path,host='unrelated.invalid')[0]==403
    print('PASS excluded files, path boundaries and host checks')
    def download(_):
        code,data=query(path+'demo.dat')
        assert code==200 and data==b'FILE'*1024*1024*4
    with concurrent.futures.ThreadPoolExecutor(max_workers=4) as pool:
        list(pool.map(download,range(4)))
    print('PASS four simultaneous 16 MiB downloads')
    conn=http.client.HTTPConnection('127.0.0.1',port,timeout=6)
    conn.request('GET',path+'demo.dat')
    reply=conn.getresponse()
    assert reply.status==200 and reply.read(4)==b'FILE'
    advance()
    second=line()
    try:
        assert len(reply.read())<16*1024*1024-4
    except (ConnectionError,http.client.IncompleteRead):
        pass
    conn.close()
    assert url!=second and query(path)[0]==404
    assert query(urllib.parse.urlsplit(second).path)[0]==200
    advance()
    assert server.wait(8)==0
    with socket.socket() as conn:
        conn.settimeout(1)
        assert conn.connect_ex(('127.0.0.1',port))!=0
    print('PASS stop mid-transfer, same-port restart, expired link and closed socket')
finally:
    if server.poll() is None:
        server.terminate()
        server.wait(8)
    subprocess.run(['attrib','-h',str(root/'hidden.txt')],check=True)
