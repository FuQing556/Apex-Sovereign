"""Generate the mountain ambience and short race cues without replacing existing clips."""
import numpy as np

from bake_driving_sounds import RATE, TAU, colour, time, transient, write


def bake():
    rng = np.random.default_rng(310155)

    def texture(t, *bands):
        return colour(rng.normal(size=len(t)), bands)

    t = time(12)
    gust = .53 + .22*np.cos(TAU*t/12) + .11*np.sin(TAU*t/4)
    valley = texture(t, (230, 150, 1), (620, 190, .22))
    canopy = []
    for _ in range(2):
        needles = texture(t, (860, 440, 1), (2490, 590, .48), (4200, 450, .13))
        canopy.append(gust*valley + (.18 + gust**2)*needles)
    write("RidgeAir", np.column_stack(canopy))

    # A distant corvid pair: uneven glottal pulses, with separate roughness
    # and throat resonances, and different phrasing on either side of the valley.
    for name, calls in [("RidgeRook", [(0, .31, 405), (.56, .26, 370)]),
                        ("RidgeRookReply", [(0, .42, 329)])]:
        t = time(calls[-1][0] + calls[-1][1] + .18)
        voice = np.zeros_like(t)
        for onset, duration, pitch in calls:
            u = np.clip((t-onset)/duration, 0, 1)
            hz = pitch*(1+.25*np.sin(np.pi*u)-.27*u+.024*np.sin(TAU*29*t))
            phase = TAU*np.cumsum(hz)/RATE
            throat = sum(np.sin(h*phase)*weight for h, weight in [(1,.17),(2,.27),(3,.53),(4,.4),(5,.18)])
            rasp = texture(t, (1480, 390, 1), (2200, 350, .5))
            voice += np.sin(np.pi*u)**1.25 * (throat*(.8+.2*np.sin(phase*.5))+.27*rasp)
        transient(name, t, voice+.10*np.roll(voice, int(.071*RATE)))

    t = time(.36)
    thud = np.sin(TAU*(84*t-49*t*t))*np.exp(-19*t)
    bush = texture(t,(240,100,1),(820,320,.47))
    transient("SuspensionSettle", t, thud + .42*bush*np.exp(-24*t)
              + .18*np.sin(TAU*174*t)*np.exp(-20*abs(t-.047)))

    t = time(.35)
    grit = np.zeros_like(t)
    for onset in [0,.019,.055,.097,.154,.22]:
        age = np.maximum(0,t-onset)
        ring = np.sin(TAU*rng.uniform(1200,3300)*age)
        grit += (age>0)*np.exp(-rng.uniform(65,135)*age)*(ring+.6*rng.normal(size=len(t)))*np.exp(-7*onset)
    transient("VergeGrit", t, grit, attack=.001)

    t = time(1.4)
    friction = texture(t,(480,200,.60),(1780,570,1),(3700,530,.36))
    seams = .65+.18*np.cos(TAU*7*t/1.4)+.13*np.sin(TAU*19*t/1.4)
    write("BarrierScrape", friction*seams+.15*np.sin(TAU*737*t/1.4 + 2*np.sin(TAU*23*t/1.4)))

    t = time(.36)
    notes = np.zeros_like(t)
    for start,hz in [(0,698.46),(.115,932.33)]:
        age = np.maximum(t-start,0)
        notes += (1-np.exp(-age*250))*np.exp(-age*14)*(np.sin(TAU*hz*age)+.13*np.sin(TAU*2*hz*age))
    transient("LapSplit",t,notes)


if __name__ == "__main__":
    bake()
