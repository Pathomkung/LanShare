"""Seed an empty test folder, then check a LAN Share instance on loopback."""

import argparse
import html
import http.client
import ipaddress
from html.parser import HTMLParser
from pathlib import Path
import re
from urllib.parse import unquote, urljoin, urlsplit


FOLDER = "โฟลเดอร์ 01 & 02"
NESTED = "ชุดย่อย #2"
DATA = "ตัวอย่าง 100% + #1.bin"
DOC = "A &amp; B.html"
FIXTURES = {
    DOC: "<p>เอกสารทดสอบ</p>\r\n".encode(),
    "empty.txt": b"",
    FOLDER + "/" + DATA: bytes(range(256)) * 1025 + b"\xff\x00",
    FOLDER + "/" + NESTED + "/ทดสอบ.txt": "สวัสดี LAN Share\n".encode(),
}


def require(ok, reason):
    if not ok:
        raise AssertionError(reason)


def seed(root):
    root.mkdir(parents=True, exist_ok=True)
    require(not any(root.iterdir()), "Seed requires an empty directory.")
    for name, content in FIXTURES.items():
        path = root / name
        path.parent.mkdir(parents=True, exist_ok=True)
        with path.open("xb") as stream:
            stream.write(content)
    (root / "empty folder").mkdir()
    print("PASS seeded four files and three subdirectories")


class Links(HTMLParser):
    def __init__(self):
        super().__init__()
        self.hrefs = []

    def handle_starttag(self, tag, attrs):
        if tag == "a" and (href := dict(attrs).get("href")):
            self.hrefs.append(href)


def check(root, base):
    origin = urlsplit(base)
    require(origin.scheme == "http" and origin.hostname and
            (origin.hostname == "localhost" or ipaddress.ip_address(origin.hostname).is_loopback),
            "Only loopback HTTP is supported.")
    require(not origin.query and not origin.fragment and origin.path.strip("/"),
            "Provide the per-session root link.")
    require(all((root / path).read_bytes() == data for path, data in FIXTURES.items()),
            "Check expects the original seed folder.")

    def fetch(url, method="GET", headers=None):
        parsed = urlsplit(url)
        require((parsed.scheme, parsed.netloc) == (origin.scheme, origin.netloc),
                "Page linked outside this server.")
        connection = http.client.HTTPConnection(origin.hostname, origin.port, timeout=10)
        try:
            target = parsed.path + ("?" + parsed.query if parsed.query else "")
            connection.request(method, target, headers=headers or {})
            reply = connection.getresponse()
            return reply.status, reply.headers, reply.read()
        finally:
            connection.close()

    def listing(url, *names):
        status, headers, body = fetch(url)
        require(status == 200 and headers.get_content_type() == "text/html",
                f"Expected directory listing, received HTTP {status}.")
        source = body.decode("utf-8")
        parser = Links()
        parser.feed(source)
        parser.close()
        urls = [urljoin(url, href) for href in parser.hrefs]
        found = {}
        for name in names:
            require(name in html.unescape(source), f"Missing or incorrectly escaped name {name}")
            links = [item for item in urls if
                     unquote(urlsplit(item).path.rstrip("/").rsplit("/", 1)[-1]) == name]
            require(links, f"No clickable entry for {name}")
            found[name] = links[0]
        return found

    top = listing(base, DOC, "empty.txt", FOLDER, "empty folder")
    listing(top["empty folder"])
    sub = listing(top[FOLDER], DATA, NESTED)
    deep = listing(sub[NESTED], "ทดสอบ.txt")
    print("PASS directory listings, HTML escaping, nested links, empty folder")

    downloads = {
        DOC: top[DOC],
        "empty.txt": top["empty.txt"],
        FOLDER + "/" + DATA: sub[DATA],
        FOLDER + "/" + NESTED + "/ทดสอบ.txt": deep["ทดสอบ.txt"],
    }
    for relative, url in downloads.items():
        expected = FIXTURES[relative]
        status, headers, body = fetch(url)
        require(status == 200 and body == expected, f"Content mismatch for {relative}")
        disposition = headers.get("Content-Disposition", "")
        require(disposition.lower().startswith("attachment"), f"Inline file {relative}")
        if not relative.isascii():
            name = re.search(r"filename\*=UTF-8''([^;]+)", disposition, re.I)
            require(name and unquote(name.group(1)) == Path(relative).name,
                    f"Bad UTF-8 filename for {relative}")
        status, headers, body = fetch(url, "HEAD")
        require(status == 200 and not body and headers.get("Content-Length") == str(len(expected)),
                f"HEAD metadata mismatch for {relative}")
    print("PASS full downloads, exact bytes, attachment names, HEAD")

    expected = FIXTURES[FOLDER + "/" + DATA]
    status, headers, body = fetch(sub[DATA], headers={"Range": "bytes=135-65793"})
    require(status == 206 and body == expected[135:65794] and
            headers.get("Content-Range") == f"bytes 135-65793/{len(expected)}",
            f"Invalid partial download response, HTTP {status}")
    print("PASS partial download")

    token = origin.path.strip("/").split("/")[-1]
    invalid = ("a" if token[0] != "a" else "b") + token[1:]
    for url in (urljoin(base, "/"), base.replace("/" + token, "/" + invalid, 1)):
        status, _, _ = fetch(url)
        require(status in (400, 401, 403, 404, 410), f"Unexpected access response HTTP {status}")
    for method in ("POST", "PUT", "DELETE"):
        status, _, _ = fetch(top["empty.txt"], method)
        require(status in (400, 401, 403, 404, 405, 501), f"Unexpected {method} status {status}")
    require(all((root / path).read_bytes() == data for path, data in FIXTURES.items()),
            "File contents changed.")
    print("PASS absent/incorrect session link, read-only methods, unchanged originals")


if __name__ == "__main__":
    cli = argparse.ArgumentParser(description=__doc__)
    commands = cli.add_subparsers(dest="mode", required=True)
    commands.add_parser("seed").add_argument("directory", type=Path)
    test = commands.add_parser("check")
    test.add_argument("directory", type=Path)
    test.add_argument("link")
    args = cli.parse_args()
    if args.mode == "seed":
        seed(args.directory)
    else:
        check(args.directory, args.link)
