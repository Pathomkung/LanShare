import os, subprocess, socket
from pathlib import Path
from urllib.parse import urlsplit
from playwright.sync_api import sync_playwright
from check_share import FOLDER, DATA, FIXTURES
os.chdir(Path(__file__).resolve().parent)
with socket.socket() as probe:
    probe.bind(('127.0.0.1',0))
    port=probe.getsockname()[1]
server=subprocess.Popen(['dotnet','ServerCheck/bin/Debug/net10.0-windows/ServerCheck.dll','shared',str(port)],stdin=subprocess.PIPE,stdout=subprocess.PIPE,text=True)
try:
    url=server.stdout.readline().strip()
    assert url.startswith('http://127.0.0.1:')
    with sync_playwright() as p:
        browser=p.chromium.launch(channel='chrome',headless=True)
        for width,height in [(320,720),(390,780),(1100,680)]:
            context = browser.new_context(viewport={'width':width,'height':height},accept_downloads=True)
            page = context.new_page()
            html = page.locator('html')
            fits_width = '(node) => node.scrollWidth <= node.clientWidth'
            assert page.goto(url).headers['content-language'] == 'th'
            assert html.evaluate(fits_width)
            to_english = page.get_by_role('link', name='TH · สลับเป็นภาษาอังกฤษ (English)', exact=True)
            idle_color = to_english.evaluate('(node) => getComputedStyle(node).backgroundColor')
            if width == 1100:
                to_english.press('Enter')
            else:
                to_english.click()
            assert page.url == url + '?lang=en' and html.get_attribute('lang') == 'en'
            to_thai = page.get_by_role('link', name='EN · Switch to Thai (ไทย)', exact=True)
            assert to_thai.evaluate('(node) => getComputedStyle(node).backgroundColor') == idle_color
            assert page.reload().headers['content-language'] == 'en'
            assert page.request.get(url + '?lang=th').headers['content-language'] == 'th'
            cookies = context.cookies(url)
            assert any(cookie['name'] == 'LanShareLanguage' and cookie['value'] == 'en'
                       and cookie['path'] == urlsplit(url).path and cookie['expires'] > 0 for cookie in cookies)
            page.close()
            page = context.new_page()
            html = page.locator('html')
            assert page.goto(url).headers['content-language'] == 'en'
            if width == 1100:
                other_receiver = browser.new_page()
                assert other_receiver.goto(url).headers['content-language'] == 'th'
                other_receiver.close()
            assert html.evaluate(fits_width)
            page.screenshot(path=f'list-{width}.png')
            page.get_by_role('link').filter(has_text=FOLDER).click()
            assert html.get_attribute('lang') == 'en' and html.evaluate(fits_width)
            with page.expect_download(timeout=5000) as dl:
                page.get_by_role('link').filter(has_text=DATA).click()
            assert dl.value.suggested_filename==DATA,dl.value.suggested_filename
            assert dl.value.path().read_bytes()==FIXTURES[FOLDER+'/'+DATA]
            folder_path = urlsplit(page.url).path
            page.get_by_role('link', name='EN · Switch to Thai (ไทย)', exact=True).click()
            assert urlsplit(page.url).path == folder_path and html.get_attribute('lang') == 'th'
            page.get_by_role('link',name='shared',exact=True).click()
            assert page.url == url and html.get_attribute('lang') == 'th'
            context.close()
            print(f'PASS browser {width}px: language remembered on the original link, subfolder, download, and breadcrumbs')
        browser.close()
finally:
    if server.poll() is None:
        server.stdin.write('\n\n')
        server.stdin.flush()
        server.wait(8)
