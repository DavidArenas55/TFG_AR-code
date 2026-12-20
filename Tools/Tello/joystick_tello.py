import sys
import time


def read_controls(mando):
    lateral = mando.get_axis(0)
    avance = mando.get_axis(1)
    buttons = [mando.get_button(i) for i in range(4, 10)]
    order = (
        round(30 * lateral) if abs(lateral) >= 0.15 else 0,
        round(-30 * avance) if abs(avance) >= 0.15 else 0,
        20 * (buttons[3] - buttons[2]),
        40 * (buttons[1] - buttons[0]),
    )
    return order, any(buttons[:4]), buttons[4], buttons[5]


def pilot(tello, telemetry, stop_requested):
    status = telemetry.set_joystick_status
    pygame = None
    landing_needed = False
    try:
        import pygame

        pygame.display.init()
        pygame.joystick.init()
        if not pygame.joystick.get_count():
            status("Conecta el joystick antes de pulsar Play", alert="warning")
            return

        mando = pygame.joystick.Joystick(0)
        if mando.get_numaxes() < 2 or mando.get_numbuttons() < 10:
            status("El joystick requiere dos ejes y diez botones", alert="error")
            return

        instance = mando.get_instance_id()
        pygame.event.pump()
        previous_select = bool(mando.get_button(8))
        previous_state = None
        last_packet = float("-inf")
        status(f"Joystick listo: {mando.get_name()}")

        while not stop_requested.is_set():
            if any(event.type == pygame.JOYDEVICEREMOVED and event.instance_id == instance
                   for event in pygame.event.get()):
                status("Joystick desconectado", alert="error")
                return

            now = time.monotonic()
            state = tello.get_current_state()
            if state and state is not previous_state:
                previous_state = state
                last_packet = now

            order, flight_buttons, select, start = read_controls(mando)
            telemetry.set_joystick_order(order)
            if landing_needed:
                if now - last_packet >= 3:
                    status("Sin telemetría reciente")
                    return
                if start:
                    return
                tello.send_rc_control(*order)
            elif select and not previous_select and not start:
                if any(order) or flight_buttons:
                    status("Suelta los controles y vuelve a pulsar Select", alert="warning")
                elif now - last_packet >= 1 or state.get("yaw") is None:
                    status("Esperando telemetría reciente para despegar", alert="warning")
                elif not stop_requested.is_set():
                    telemetry.begin_flight(state["yaw"])
                    status("Despegando")
                    landing_needed = True
                    # Una sola petición de despegue, con el tiempo de respuesta del SDK.
                    response = tello.send_command_with_return("takeoff", timeout=tello.TAKEOFF_TIMEOUT)
                    answer = response.strip().lower()
                    if answer != "ok":
                        if "high temp" in answer:
                            landing_needed = False
                            status("Despegue rechazado por temperatura alta", alert="error")
                        else:
                            status(f"Despegue sin confirmar: {response}", alert="error")
                        return
                    tello.is_flying = True
                    status("En vuelo · Start para aterrizar")
            previous_select = select
            stop_requested.wait(0.05)
    except Exception as error:
        status(f"Joystick Tello: {error}", alert="error")
    finally:
        try:
            telemetry.set_joystick_order((0, 0, 0, 0))
            if landing_needed:
                status("Aterrizando")
                tello.is_flying = True
                try:
                    try:
                        tello.send_rc_control(0, 0, 0, 0)
                    finally:
                        tello.land()
                    status("Aterrizaje confirmado · Vuelve al menú para otro vuelo")
                except Exception as error:
                    status(f"Aterrizaje sin confirmar: {error}", alert="error")
                    print(f"Tello: aterrizaje sin confirmar: {error}", file=sys.stderr, flush=True)
        finally:
            if pygame is not None:
                pygame.quit()
