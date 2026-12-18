#!/usr/bin/env python3
"""
Role-based access check (test case TC09): signs in as each role and requests every protected area.
Prints one line per request and the number of correct answers. Needs only the Python standard library.

    1. start the site:   dotnet run --project src/SIMS.Web
    2. in a second terminal:   python scripts/check_access.py [http://localhost:5080]
"""
import http.cookiejar
import re
import sys
import urllib.error
import urllib.parse
import urllib.request

BASE = (sys.argv[1] if len(sys.argv) > 1 else "http://localhost:5080").rstrip("/")

ACCOUNTS = {
    "Administrator": ("admin", "Admin@123"),
    "Faculty": ("nhuom.tv", "Faculty@123"),
    "Student": ("bc00522", "Student@123"),
}

# area -> roles that may open it (Table 7 of the report)
AREAS = {
    "/Students": {"Administrator"},
    "/Courses": {"Administrator"},
    "/Data": {"Administrator"},
    "/Reports": {"Administrator", "Faculty"},
    "/Teaching": {"Faculty"},
    "/My": {"Student"},
}


def new_session():
    jar = http.cookiejar.CookieJar()
    return urllib.request.build_opener(urllib.request.HTTPCookieProcessor(jar))


def get(opener, path):
    try:
        with opener.open(BASE + path) as response:
            return response.status, response.geturl(), response.read().decode("utf-8", "replace")
    except urllib.error.HTTPError as error:
        return error.code, error.geturl(), error.read().decode("utf-8", "replace")


def login(opener, username, password):
    _, _, page = get(opener, "/Account/Login")
    token = re.search(r'name="__RequestVerificationToken"[^>]*value="([^"]+)"', page)
    data = {"Username": username, "Password": password}
    if token:
        data["__RequestVerificationToken"] = token.group(1)
    request = urllib.request.Request(BASE + "/Account/Login", urllib.parse.urlencode(data).encode())
    with opener.open(request) as response:
        return "/Account/Login" not in response.geturl()


def main():
    correct = total = 0

    # anonymous visitors must be sent to the sign-in page
    anonymous = new_session()
    for area in AREAS:
        status, final_url, _ = get(anonymous, area)
        ok = "/Account/Login" in final_url
        total += 1
        correct += ok
        print(f"{'OK ' if ok else 'BAD'} anonymous      {area:<10} -> {status} {final_url.replace(BASE, '')}")

    for role, (username, password) in ACCOUNTS.items():
        session = new_session()
        if not login(session, username, password):
            print(f"BAD cannot sign in as {username}")
            total += len(AREAS)
            continue
        for area, allowed in AREAS.items():
            status, _, _ = get(session, area)
            expected = 200 if role in allowed else 403
            ok = status == expected
            total += 1
            correct += ok
            print(f"{'OK ' if ok else 'BAD'} {role:<14} {area:<10} -> {status} (expected {expected})")

    print(f"\n{correct}/{total} answers were correct")
    return 0 if correct == total else 1


if __name__ == "__main__":
    sys.exit(main())
