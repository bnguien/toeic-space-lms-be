"""Exercise the built YARP gateway against a loopback upstream."""
import http.client
import os
from pathlib import Path
import subprocess
import threading
import time
import unittest
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer


class Upstream(BaseHTTPRequestHandler):
    def do_GET(self):
        self.send_response(200 if self.headers.get("X-Internal-Api-Key") is None else 400)
        self.end_headers()

    do_POST = do_GET


class GatewayBoundaryTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        repo = Path(__file__).resolve().parents[3]
        gateway = repo / "src/ApiGateways/ToeicSpace.ApiGateway"
        upstream = ThreadingHTTPServer(("127.0.0.1", 0), Upstream)
        worker = threading.Thread(target=upstream.serve_forever, daemon=True)
        worker.start()
        cls.addClassCleanup(upstream.server_close)
        cls.addClassCleanup(upstream.shutdown)
        cls.port = int(os.environ.get("GATEWAY_TEST_PORT", "18550"))
        env = dict(os.environ, ASPNETCORE_ENVIRONMENT="Development")
        env["ReverseProxy__Clusters__assessment-cluster__Destinations__destination1__Address"] = (
            f"http://127.0.0.1:{upstream.server_port}/"
        )
        process = subprocess.Popen(
            ["dotnet", str(gateway / "bin/Debug/net10.0/ToeicSpace.ApiGateway.dll"),
             "--urls", f"http://127.0.0.1:{cls.port}"], cwd=gateway, env=env,
        )
        cls.addClassCleanup(process.wait, timeout=5)
        cls.addClassCleanup(lambda: process.terminate() if process.poll() is None else None)
        for _ in range(50):
            if process.poll() is not None:
                raise RuntimeError(f"Gateway exited with status {process.returncode}")
            try:
                if cls.request("/assessment/api/v1/tests") == 200:
                    return
            except ConnectionError:
                pass
            time.sleep(0.1)
        raise RuntimeError("Gateway did not proxy the readiness request")

    @classmethod
    def request(cls, path, method="GET"):
        connection = http.client.HTTPConnection("127.0.0.1", cls.port, timeout=3)
        try:
            connection.request(method, path, headers={"X-Internal-Api-Key": "untrusted-test-marker"})
            response = connection.getresponse()
            response.read()
            return response.status
        finally:
            connection.close()

    def test_internal_routes_stay_private(self):
        for path in (
            "/assessment/api/v1/internal/gradebook/attempts",
            "/Assessment/API/v1/INTERNAL/gradebook/attempts",
            "/assessment/api/v1/%69nternal/gradebook/attempts",
        ):
            with self.subTest(path=path):
                self.assertEqual(404, self.request(path, "POST"))

    def test_public_route_is_forwarded_without_internal_header(self):
        self.assertEqual(200, self.request("/assessment/api/v1/tests"))


if __name__ == "__main__":
    unittest.main()
