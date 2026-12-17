import base64
import json
import ssl
import sys
import urllib.error
import urllib.request


def main():
    request_data = json.loads(sys.stdin.read())
    credentials = ("riot:" + request_data["password"]).encode("utf-8")
    headers = {"Authorization": "Basic " + base64.b64encode(credentials).decode("ascii")}
    request = urllib.request.Request(request_data["url"], headers=headers, method="GET")
    context = ssl.create_default_context()
    context.check_hostname = False
    context.verify_mode = ssl.CERT_NONE
    try:
        with urllib.request.urlopen(request, context=context, timeout=3) as response:
            result = {"status": response.status, "body": response.read().decode("utf-8")}
    except urllib.error.HTTPError as error:
        result = {"status": error.code, "error": "HTTP error"}
    except Exception as error:
        result = {"status": 0, "error": type(error).__name__}
    sys.stdout.write(json.dumps(result, separators=(",", ":")))


if __name__ == "__main__":
    main()
