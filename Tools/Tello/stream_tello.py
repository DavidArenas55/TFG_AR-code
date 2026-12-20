import argparse
from collections import deque
import json
import os
import sys
import threading
import time
from http.server import BaseHTTPRequestHandler, HTTPServer
from pathlib import Path
from urllib.parse import parse_qs, urlsplit

import cv2

os.environ["PYGAME_HIDE_SUPPORT_PROMPT"] = "1"
sys.path.insert(0, str(Path(__file__).resolve().parent / "MoreTelloLink"))

from telloLink.Dron import Dron
from joystick_tello import pilot


class TelemetryBuffer:
    def __init__(self):
        self.samples = deque(maxlen=128)
        self.lock = threading.Lock()
        self.pad_status = "Activando detección inferior"
        self.joystick_status = "Iniciando joystick"
        self.joystick_alerts = deque(maxlen=16)
        self.joystick_alert_id = 0
        self.joystick_order = (0, 0, 0, 0)
        self.flight_id = 0
        self.takeoff_yaw = 0

    def set_joystick_status(self, status, *, alert=None):
        with self.lock:
            self.joystick_status = status
            if alert:
                self.joystick_alert_id += 1
                self.joystick_alerts.append({
                    "id": self.joystick_alert_id, "severity": alert, "message": status
                })

    def set_joystick_order(self, order):
        with self.lock:
            self.joystick_order = order

    def begin_flight(self, yaw):
        with self.lock:
            self.flight_id += 1
            self.takeoff_yaw = yaw

    def capture(self, tello, stop_requested):
        previous = None
        sequence = 0
        while not stop_requested.is_set():
            state = tello.get_current_state()
            # DJITelloPy sustituye el diccionario con cada datagrama recibido.
            if state and state is not previous:
                previous = state
                sequence += 1
                sample = {"sequence": sequence, "timeSeconds": time.monotonic()}
                for field in ("vgx", "vgy", "yaw", "h", "mid", "x", "y", "mpry"):
                    if field in state:
                        sample[field] = state[field]
                sample["hasMotion"] = all(field in state for field in ("vgx", "vgy", "yaw"))
                sample["hasHeight"] = "h" in state
                sample["hasPad"] = (
                    state.get("mid") in range(1, 9) and "x" in state and "y" in state
                )
                with self.lock:
                    sample["flightId"] = self.flight_id
                    sample["takeoffYaw"] = self.takeoff_yaw
                    self.samples.append(sample)
            stop_requested.wait(0.01)

    def read_after(self, sequence):
        with self.lock:
            return {
                "padStatus": self.pad_status,
                "joystickStatus": self.joystick_status,
                "joystickAlerts": list(self.joystick_alerts),
                "joystickOrder": self.joystick_order,
                "samples": [sample for sample in self.samples if sample["sequence"] > sequence],
            }


class FrameHandler(BaseHTTPRequestHandler):
    def setup(self):
        self.request.settimeout(1)
        super().setup()

    def do_GET(self):
        url = urlsplit(self.path)
        if url.path == "/telemetry":
            try:
                after = int(parse_qs(url.query).get("after", ["0"])[0])
            except ValueError:
                self.send_error(400, "Secuencia no válida")
                return
            body = json.dumps(self.server.telemetry.read_after(after)).encode("utf-8")
            self.send_body(body, "application/json")
            return

        if self.path != "/frame.jpg":
            self.send_error(404)
            return

        frame = self.server.drone.frame_reader.frame
        if frame is None:
            self.send_error(503, "Esperando imagen del Tello")
            return

        bgr = cv2.cvtColor(frame, cv2.COLOR_RGB2BGR)
        encoded, jpeg = cv2.imencode(".jpg", bgr)
        if not encoded:
            self.send_error(503, "Imagen no disponible")
            return

        self.send_body(jpeg.tobytes(), "image/jpeg")

    def send_body(self, body, content_type):
        self.send_response(200)
        self.send_header("Content-Type", content_type)
        self.send_header("Content-Length", str(len(body)))
        self.send_header("Cache-Control", "no-store")
        self.end_headers()
        self.wfile.write(body)

    def log_message(self, format, *args):
        # Unity consulta este endpoint repetidamente.
        pass


def watch_unity_input(stop_requested):
    sys.stdin.read()
    stop_requested.set()


def main():
    parser = argparse.ArgumentParser(description="Sirve imágenes del Tello en localhost.")
    parser.add_argument("--unity", action="store_true", help="Detiene el vídeo al cerrar stdin.")
    args = parser.parse_args()

    stop_requested = threading.Event()
    if args.unity:
        threading.Thread(target=watch_unity_input, args=(stop_requested,), daemon=True).start()

    address = ("127.0.0.1", 8765)
    with HTTPServer(address, FrameHandler) as server:
        server.timeout = 0.25
        drone = Dron()
        server.drone = drone
        telemetry = TelemetryBuffer()
        server.telemetry = telemetry
        sampler = None
        pilot_thread = None
        try:
            drone.tello.connect()
            if stop_requested.is_set():
                return

            for command in ("mon", "mdirection 0"):
                if stop_requested.is_set():
                    return
                response = drone.tello.send_command_with_return(command, timeout=2)
                if response.strip().lower() != "ok":
                    telemetry.pad_status = f"El Tello no confirmó {command}"
                    break
            else:
                telemetry.pad_status = "Detección inferior activa"

            if stop_requested.is_set():
                return
            drone.start_video()
            sampler = threading.Thread(target=telemetry.capture, args=(drone.tello, stop_requested))
            sampler.start()
            pilot_thread = threading.Thread(target=pilot, args=(drone.tello, telemetry, stop_requested))
            pilot_thread.start()
            print(f"Vídeo disponible en http://{address[0]}:{address[1]}/frame.jpg", flush=True)
            while not stop_requested.is_set():
                server.handle_request()
        finally:
            stop_requested.set()
            if pilot_thread is not None:
                # Mantener la conexión abierta mientras el piloto intenta aterrizar.
                pilot_thread.join()
            if sampler is not None:
                sampler.join()
            # end() apaga la emisión si sigue activa y detiene el lector de vídeo.
            drone.tello.end()


if __name__ == "__main__":
    try:
        main()
    except KeyboardInterrupt:
        pass
