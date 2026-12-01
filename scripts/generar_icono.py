"""Genera el ícono de TecnoStore en todos los tamaños.

Una bolsita de mandado blanca sobre un cuadro negro con esquina continua
(superelipse, como los íconos de Apple). Monocromático, igual que la app.

    python3 scripts/generar_icono.py

Salidas:
  03_WindowsForms/TecnoStore/TecnoStore.ico   ícono del .exe, ventanas y acceso del escritorio
  03_WindowsForms/TecnoStore/TecnoStore.png   el ícono en 256 px para las animaciones de la app
  preview/public/favicon.ico, icono.svg, apple-touch-icon.png
"""
import math
import os
import struct
from PIL import Image, ImageDraw

RAIZ = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
TINTA, PAPEL = (10, 10, 10, 255), (250, 250, 250, 255)
MARGEN, N = 0.04, 5.0          # margen alrededor y exponente de la superelipse


def superelipse(cx, cy, r, n=N, pasos=720):
    pts = []
    for i in range(pasos):
        t = 2 * math.pi * i / pasos
        c, s = math.cos(t), math.sin(t)
        pts.append((cx + r * math.copysign(abs(c) ** (2 / n), c), cy + r * math.copysign(abs(s) ** (2 / n), s)))
    return pts


# Bolsita en coordenadas de 0 a 1: cuerpo un poco más ancho abajo, con esquinas
# redondas, un asa en arco y dos ojales donde entra el asa.
CUERPO = [(0.285, 0.405), (0.715, 0.405), (0.745, 0.765), (0.255, 0.765)]
RADIO_CUERPO = 0.07
ASA = (0.385, 0.215, 0.615, 0.525)      # caja del arco (solo se dibuja la mitad de arriba)
GROSOR_ASA = 0.058
OJAL_Y, OJAL_R = 0.505, 0.024


def esquinas(poligono, radio, pasos=10):
    """Redondea las esquinas de un polígono convexo (arco tangente en cada vértice)."""
    n, pts = len(poligono), []
    for k in range(n):
        p0, p1, p2 = poligono[k - 1], poligono[k], poligono[(k + 1) % n]
        a = (p0[0] - p1[0], p0[1] - p1[1]); b = (p2[0] - p1[0], p2[1] - p1[1])
        la, lb = math.hypot(*a), math.hypot(*b)
        a = (a[0] / la, a[1] / la); b = (b[0] / lb, b[1] / lb)
        ang = math.acos(max(-1, min(1, a[0] * b[0] + a[1] * b[1])))
        d = radio / math.tan(ang / 2)
        t1 = (p1[0] + a[0] * d, p1[1] + a[1] * d); t2 = (p1[0] + b[0] * d, p1[1] + b[1] * d)
        for i in range(pasos + 1):   # curva cuadrática con el vértice como control
            u = i / pasos
            pts.append(((1 - u) ** 2 * t1[0] + 2 * u * (1 - u) * p1[0] + u * u * t2[0],
                        (1 - u) ** 2 * t1[1] + 2 * u * (1 - u) * p1[1] + u * u * t2[1]))
    return pts


def bolsa(escala, dx=0.0, dy=0.0):
    f = lambda p: ((p[0] + dx) * escala, (p[1] + dy) * escala)
    return [f(p) for p in esquinas(CUERPO, RADIO_CUERPO)]


def ojales():
    return [(x, OJAL_Y) for x in (ASA[0] + GROSOR_ASA / 2, ASA[2] - GROSOR_ASA / 2)]


def dibujar(tam):
    s = 1024
    im = Image.new('RGBA', (s, s), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    d.polygon(superelipse(s / 2, s / 2, s * (0.5 - MARGEN)), fill=TINTA)
    x0, y0, x1, y1 = (v * s for v in ASA)
    g = GROSOR_ASA * s
    d.arc([x0, y0, x1, y1], 180, 360, fill=PAPEL, width=int(g))
    for x in (x0 + g / 2, x1 - g / 2):   # puntas del asa redondas
        d.ellipse([x - g / 2, (y0 + y1) / 2 - g / 2, x + g / 2, (y0 + y1) / 2 + g / 2], fill=PAPEL)
    d.polygon(bolsa(s), fill=PAPEL)
    for cx, cy in ojales():
        d.ellipse([(cx - OJAL_R) * s, (cy - OJAL_R) * s, (cx + OJAL_R) * s, (cy + OJAL_R) * s], fill=TINTA)
    return im.resize((tam, tam), Image.LANCZOS)


def svg():
    pts = lambda l: ' '.join('%.2f,%.2f' % p for p in l)
    g = GROSOR_ASA * 100
    x0, y0, x1, y1 = (v * 100 for v in ASA)
    cy = (y0 + y1) / 2
    asa = ('<path d="M%.2f %.2f A%.2f %.2f 0 0 1 %.2f %.2f" fill="none" stroke="#fafafa" stroke-width="%.2f" stroke-linecap="round"/>'
           % (x0 + g / 2, cy, (x1 - x0) / 2 - g / 2, (y1 - y0) / 2 - g / 2, x1 - g / 2, cy, g))
    ojal = ''.join('<circle cx="%.2f" cy="%.2f" r="%.2f" fill="#0a0a0a"/>' % (x * 100, y * 100, OJAL_R * 100) for x, y in ojales())
    return ('<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 100 100"><polygon points="%s" fill="#0a0a0a"/>%s'
            '<polygon points="%s" fill="#fafafa"/>%s</svg>\n'
            % (pts(superelipse(50, 50, 50 * (1 - 2 * MARGEN), pasos=180)), asa, pts(bolsa(100)), ojal))


def escribir_ico(ruta, imagenes):
    """ICO clásico: hasta 64 px en mapa de bits (lo lee cualquier versión de
    System.Drawing) y 256 px en PNG (como lo hace Windows)."""
    datos = []
    for im in imagenes:
        w, h = im.size
        if w >= 256:
            import io
            b = io.BytesIO(); im.save(b, 'PNG'); datos.append(b.getvalue()); continue
        px = im.convert('RGBA').load()
        filas = b''.join(bytes(c for x in range(w) for c in (px[x, y][2], px[x, y][1], px[x, y][0], px[x, y][3])) for y in range(h - 1, -1, -1))
        mascara = bytes(((w + 31) // 32) * 4 * h)   # todo visible: manda el canal alfa
        cabecera = struct.pack('<IiiHHIIiiII', 40, w, h * 2, 1, 32, 0, len(filas) + len(mascara), 0, 0, 0, 0)
        datos.append(cabecera + filas + mascara)
    salida = struct.pack('<HHH', 0, 1, len(imagenes))
    pos = 6 + 16 * len(imagenes)
    for im, d in zip(imagenes, datos):
        w = im.size[0]
        salida += struct.pack('<BBBBHHII', w % 256, w % 256, 0, 0, 1, 32, len(d), pos)
        pos += len(d)
    open(ruta, 'wb').write(salida + b''.join(datos))


if __name__ == '__main__':
    tamanos = [16, 20, 24, 32, 40, 48, 64, 128, 256]
    ico = os.path.join(RAIZ, '03_WindowsForms', 'TecnoStore', 'TecnoStore.ico')
    escribir_ico(ico, [dibujar(t) for t in tamanos])
    dibujar(256).save(ico[:-4] + '.png')
    pub = os.path.join(RAIZ, 'preview', 'public')
    dibujar(48).save(os.path.join(pub, 'favicon.ico'), sizes=[(16, 16), (32, 32), (48, 48)], append_images=[dibujar(16), dibujar(32)])
    dibujar(180).save(os.path.join(pub, 'apple-touch-icon.png'))
    open(os.path.join(pub, 'icono.svg'), 'w').write(svg())
    for p in (ico, ico[:-4] + '.png', os.path.join(pub, 'favicon.ico'), os.path.join(pub, 'icono.svg'), os.path.join(pub, 'apple-touch-icon.png')):
        print(os.path.relpath(p, RAIZ), os.path.getsize(p), 'bytes')
