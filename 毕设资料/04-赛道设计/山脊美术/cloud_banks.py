"""Bake four wind-sheared cumulus banks from density and directional transmission."""
from pathlib import Path

import numpy as np
from PIL import Image
from scipy.ndimage import gaussian_filter, shift, zoom


def bake(seed):
    rng = np.random.default_rng(seed)
    layers, height, width = 48, 256, 512
    z, y, x = np.ogrid[-1:1:layers*1j, 1:-1:height*1j, -1:1:width*1j]
    envelope = np.full((layers, height, width), -3, dtype=np.float32)
    for k in range(20):
        cx = -.66 + k / 19 * 1.32 + rng.uniform(-.06, .06)
        crown = 1 - abs(cx) ** 1.2
        cy = -.24 + rng.uniform(-.06, .49) * crown
        cz = rng.uniform(-.27, .27)
        rx = rng.uniform(.10, .24)
        ry = rng.uniform(.16, .44) * crown + .08
        rz = rng.uniform(.26, .59)
        field = 1 - np.sqrt(((x-cx)/rx)**2 + ((y-cy)/ry)**2 + ((z-cz)/rz)**2)
        np.maximum(envelope, field, out=envelope)
    noise = np.zeros_like(envelope)
    for scale, weight in ((42,.30),(19,.19),(9,.115),(4,.063),(2,.032)):
        size = (max(4,layers//(scale//2)), height//scale+2, width//scale+2)
        knots = rng.normal(size=size).astype('float32')
        noise += zoom(knots, np.array(noise.shape)/size, order=1) * weight
    density = np.clip((envelope + noise) * 1.65, 0, 1)
    # Erode the floor into thin wind shreds. Preserve completely clear gutters for mipmaps.
    density *= np.clip((y+.82+noise*.3)*7, 0, 1)
    density *= np.clip((.97-np.abs(x))*16, 0, 1) * np.clip((.95-np.abs(y))*15, 0, 1)
    # Transmission from the upper left. March back-to-front, accumulating premultiplied radiance.
    shadow = np.zeros_like(density)
    for step in (2,5,10,18,30):
        shadow += shift(density, (-step*.28,step*.80,step*.65), order=1, prefilter=False)
    sun = np.exp(-.80*shadow)
    shade = np.array([.60,.69,.77]); lit = np.array([.99,.966,.902])
    rgb = np.zeros((height,width,3), dtype=np.float32)
    alpha = np.zeros((height,width), dtype=np.float32)
    for d,light in zip(density,sun):
        a = 1-np.exp(-d*.23)
        c = shade + (lit-shade)*light[...,None]
        rgb = c*a[...,None] + rgb*(1-a[...,None])
        alpha = a + alpha*(1-a)
    rgb /= np.maximum(alpha[...,None], 1e-5)
    return (np.dstack((rgb,gaussian_filter(alpha,.4)))*255).clip(0,255).astype('uint8')


def shelf_noise(target):
    """Periodic three-dimensional weather noise; 64 z slices in an 8 by 8 atlas."""
    rng = np.random.default_rng(7701)
    freq = np.fft.fftfreq(64)
    radius = np.sqrt(freq[:,None,None]**2+freq[None,:,None]**2+freq[None,None,:]**2)
    channels = []
    for cutoff in (.040,.083,.175):
        samples = np.fft.fftn(rng.normal(size=(64,64,64)))
        samples *= np.exp(-.5*(radius/cutoff)**2)
        value = np.fft.ifftn(samples).real
        channels.append(np.clip(.5+.17*(value-value.mean())/value.std(), 0, 1))
    volume=(np.stack(channels,axis=-1)*255).astype('uint8')
    atlas=np.zeros((8*68,8*68,3),np.uint8)
    for z,section in enumerate(volume):
        row=7-z//8
        atlas[row*68:(row+1)*68,z%8*68:(z%8+1)*68]=np.pad(section,((2,2),(2,2),(0,0)),mode="wrap")
    Image.fromarray(atlas).save(target)


if __name__ == '__main__':
    atlas = Image.new('RGBA',(1024,512))
    for i,seed in enumerate((920,192,347,853)):
        atlas.paste(Image.fromarray(bake(seed)),((i%2)*512,(i//2)*256))
    atlas.save(Path(__file__).resolve().parents[3]/'Assets/_Project/Tracks/RidgeArt/Valley cloud banks.png')
    shelf_noise(Path(__file__).resolve().parents[3]/'Assets/_Project/Tracks/RidgeArt/Cloud shelf density.png')
