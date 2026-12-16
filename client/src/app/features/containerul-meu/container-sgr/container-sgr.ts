import {
  Component, ElementRef, NgZone, OnDestroy, afterNextRender, computed, effect, inject, input, signal, untracked, viewChild
} from '@angular/core';
import * as Matter from 'matter-js';

// Geamul containerului din SVG (viewBox 520 × 680): x 66–394, y 120–520.
// Fizica lucrează în aceste unități, iar canvas-ul se scalează la mărimea reală.
const LATIME = 328;
const INALTIME = 400;

// o sticlă: corpul fizic e un dreptunghi cu colțuri rotunjite
const STICLA_L = 18;
const STICLA_H = 46;

// PET verde, PET transparent, sticlă maro, PET alb
const CULORI = [
  { corp: '#7cc49f', contur: '#2f7a52', capac: '#1f6b3f' },
  { corp: '#a9d8ec', contur: '#4a8fb0', capac: '#2b6f9e' },
  { corp: '#c58b5a', contur: '#86562f', capac: '#5b3519' },
  { corp: '#eef4f6', contur: '#9fb4bc', capac: '#c0392b' }
];

const PAS_MS = 1000 / 60;
const PASI_ASEZARE = 360;        // sticlele existente se așază înainte să cadă cele noi
const BUGET_ASEZARE_MS = 8;      // câtă fizică de așezare rulează, cel mult, pe cadrul de animație
const INTERVAL_CADERE_MS = 380;  // între două sticle noi
const INTERVAL_CADERE_RAPID_MS = 90; // la umplerea până la capacitate, ca golirea să nu se lase așteptată

// Golirea, în etapele din pagina „Containerul meu”: geamul crapă → perdeaua → BOING! tubul → gol
const GOLIRE_CRAPA_MS = 900;
const GOLIRE_PERDEA_MS = 600;
const GOLIRE_TUB_MS = 1400;
const GOLIRE_RIDICARE_MS = 600;

type Faza = 'normal' | 'crapa' | 'perdea' | 'tub' | 'ridicare';

// câte sticle sunt deja în geam, câte cad acum, dacă urmează o golire și câte cad după ea
type PlanGeam = { existente: number; primaCadere: number; golire: boolean; aDouaCadere: number };

@Component({
  selector: 'app-container-sgr',
  templateUrl: './container-sgr.html',
  styleUrl: './container-sgr.scss'
})
export class ContainerSgr implements OnDestroy {
  readonly nume = input('');
  // sticlele din container acum (după ultima golire)
  readonly sticle = input(0);
  readonly capacitate = input(100);
  // câte dintre `sticle` cad acum, animat (cele primite de la ultima vizită)
  readonly sticleNoi = input(0);
  // containerul s-a umplut de la ultima vizită: se umple de la `inainte`, se golește, apoi cad `sticle`
  readonly golire = input(false);
  readonly inainte = input(0);

  // contorul de pe container urmărește sticlele din geam, inclusiv în timpul animației
  readonly contor = signal(0);
  readonly mesaj = signal('');

  readonly eticheta = computed(() =>
    this.nume() ? `SGR · containerul ${this.nume()}` : 'SGR · containerul tău'
  );

  private readonly geam = viewChild.required<ElementRef<HTMLCanvasElement>>('geam');
  private readonly zone = inject(NgZone);

  private engine?: Matter.Engine;
  private podea?: Matter.Body;
  private ctx?: CanvasRenderingContext2D;
  private readonly culoare = new Map<number, number>();
  private sticleFizice: Matter.Body[] = [];
  private timere: ReturnType<typeof setTimeout>[] = [];
  private deCazut = 0;
  private cadru = 0;
  private observator?: ResizeObserver;
  private scara = 1;

  private faza: Faza = 'normal';
  private inceputFaza = 0;

  constructor() {
    afterNextRender(() => this.zone.runOutsideAngular(() => this.porneste()));

    // datele vin de la API după prima afișare: la orice schimbare, containerul se reface
    effect(() => {
      const plan = this.plan();
      untracked(() => {
        if (this.engine) {
          this.zone.runOutsideAngular(() => this.umple(plan));
        } else {
          this.contor.set(plan.existente + plan.primaCadere + plan.aDouaCadere);
        }
      });
    });
  }

  ngOnDestroy(): void {
    cancelAnimationFrame(this.cadru);
    this.timere.forEach(clearTimeout);
    this.observator?.disconnect();
    if (this.engine) {
      Matter.World.clear(this.engine.world, false);
      Matter.Engine.clear(this.engine);
    }
  }

  // ce se întâmplă în geam: câte sticle sunt deja, câte cad, dacă urmează o golire și câte cad după ea
  private readonly plan = computed(() => {
    const cap = Math.max(1, this.capacitate());
    const dupa = Math.min(Math.max(0, this.sticle()), cap);
    const faraMiscare = window.matchMedia?.('(prefers-reduced-motion: reduce)').matches ?? false;

    if (this.golire() && !faraMiscare) {
      const existente = Math.min(Math.max(0, this.inainte()), cap - 1);
      return { existente, primaCadere: cap - existente, golire: true, aDouaCadere: dupa };
    }

    const noi = faraMiscare ? 0 : Math.min(Math.max(0, this.sticleNoi()), dupa);
    return { existente: dupa - noi, primaCadere: noi, golire: false, aDouaCadere: 0 };
  });

  private porneste(): void {
    const canvas = this.geam().nativeElement;
    const ctx = canvas.getContext('2d');
    if (!ctx) {
      return;
    }
    this.ctx = ctx;

    // sticlele care stau nemișcate „adorm” și nu mai consumă calcul
    this.engine = Matter.Engine.create({ enableSleeping: true });
    const perete = { isStatic: true, friction: 0.6 };
    this.podea = Matter.Bodies.rectangle(LATIME / 2, INALTIME + 25, LATIME + 200, 50, perete);
    Matter.Composite.add(this.engine.world, [
      this.podea,
      Matter.Bodies.rectangle(-25, 0, 50, INALTIME * 3, perete),
      Matter.Bodies.rectangle(LATIME + 25, 0, 50, INALTIME * 3, perete)
    ]);

    this.observator = new ResizeObserver(() => this.redimensioneaza());
    this.observator.observe(canvas);
    this.redimensioneaza();

    this.umple(this.plan());
  }

  private umple(plan: PlanGeam): void {
    const engine = this.engine!;
    cancelAnimationFrame(this.cadru);
    this.cadru = 0;
    this.timere.forEach(clearTimeout);
    this.timere = [];
    this.deCazut = 0;
    this.seteazaFaza('normal');
    this.arataMesaj('');
    if (!Matter.Composite.get(engine.world, this.podea!.id, 'body')) {
      Matter.Composite.add(engine.world, this.podea!);
    }
    this.golesteGeamul();

    // sticlele existente pornesc în rânduri de jos în sus, apoi se așază sub gravitație
    const peRand = Math.floor(LATIME / (STICLA_H + 4));
    for (let i = 0; i < plan.existente; i++) {
      const rand = Math.floor(i / peRand);
      const coloana = i % peRand;
      const x = (coloana + 0.5) * (LATIME / peRand) + (Math.random() - 0.5) * 6;
      const y = INALTIME - 12 - rand * (STICLA_L + 3);
      this.adauga(x, y, Math.PI / 2 + (Math.random() - 0.5) * 0.5);
    }
    this.actualizeazaContor();

    // așezarea (360 de pași de fizică) merge în bucăți scurte, câte una pe cadrul de animație,
    // ca pagina să nu înghețe pe telefon; abia după aceea cad sticlele noi
    this.aseaza(plan.existente > 0 ? PASI_ASEZARE : 0, () => this.dupaAsezare(plan));
  }

  // rulează `pasi` pași de așezare în bucăți pe cadre de animație: pe fiecare cadru face pași
  // până se termină sau până se epuizează bugetul de timp, apoi desenează și cedează firul
  private aseaza(pasi: number, gata: () => void): void {
    if (pasi <= 0) {
      gata();
      return;
    }

    let ramasi = pasi;
    const bucata = () => {
      const inceput = performance.now();
      do {
        Matter.Engine.update(this.engine!, PAS_MS);
        ramasi--;
      } while (ramasi > 0 && performance.now() - inceput < BUGET_ASEZARE_MS);
      this.deseneaza();
      if (ramasi > 0) {
        this.cadru = requestAnimationFrame(bucata);
      } else {
        this.cadru = 0;
        gata();
      }
    };
    this.cadru = requestAnimationFrame(bucata);
  }

  // după așezarea sticlelor existente: cad sticlele noi sau, dacă s-a umplut containerul, urmează golirea
  private dupaAsezare(plan: PlanGeam): void {
    const engine = this.engine!;
    this.actualizeazaContor();
    this.deseneaza();

    if (!plan.golire) {
      this.programeazaCaderi(plan.primaCadere, 450, INTERVAL_CADERE_MS);
      return;
    }

    // se umple până la capacitate, se golește în etape, apoi cad sticlele de după golire
    let t = this.programeazaCaderi(plan.primaCadere, 450, INTERVAL_CADERE_RAPID_MS);
    t += 1200; // ultimele sticle se așază

    this.la(t, () => {
      this.seteazaFaza('crapa');
      this.arataMesaj('Containerul e plin!');
    });
    t += GOLIRE_CRAPA_MS;

    this.la(t, () => this.seteazaFaza('perdea'));
    t += GOLIRE_PERDEA_MS;

    // în spatele perdelei, podeaua se deschide și sticlele pleacă pe tub
    this.la(t, () => {
      this.seteazaFaza('tub');
      this.arataMesaj('');
      Matter.Composite.remove(engine.world, this.podea!);
      this.sticleFizice.forEach(s => Matter.Sleeping.set(s, false));
    });
    t += GOLIRE_TUB_MS;

    this.la(t, () => {
      this.golesteGeamul();
      Matter.Composite.add(engine.world, this.podea!);
      this.actualizeazaContor();
      this.seteazaFaza('ridicare');
      this.arataMesaj('Gol, de la capăt');
    });
    t += GOLIRE_RIDICARE_MS;

    this.la(t, () => this.seteazaFaza('normal'));
    t = this.programeazaCaderi(plan.aDouaCadere, t + 200, INTERVAL_CADERE_MS);
    this.la(t + 600, () => this.arataMesaj(''));
  }

  // programează `n` sticle care cad una câte una, începând de la `start`; întoarce momentul ultimei
  private programeazaCaderi(n: number, start: number, interval: number): number {
    this.deCazut += n;
    for (let i = 0; i < n; i++) {
      this.la(start + i * interval, () => {
        this.deCazut--;
        const x = STICLA_H / 2 + Math.random() * (LATIME - STICLA_H);
        const sticla = this.adauga(x, -STICLA_H, (Math.random() - 0.5) * 1.2);
        Matter.Body.setAngularVelocity(sticla, (Math.random() - 0.5) * 0.15);
        this.actualizeazaContor();
      });
    }
    return start + Math.max(0, n - 1) * interval;
  }

  private la(ms: number, f: () => void): void {
    this.timere.push(setTimeout(() => {
      f();
      this.ruleaza();
    }, ms));
  }

  private adauga(x: number, y: number, unghi: number): Matter.Body {
    const sticla = Matter.Bodies.rectangle(x, y, STICLA_L, STICLA_H, {
      angle: unghi,
      chamfer: { radius: 6 },
      friction: 0.35,
      frictionStatic: 0.8,
      restitution: 0.18,
      density: 0.002
    });
    this.culoare.set(sticla.id, Math.floor(Math.random() * CULORI.length));
    this.sticleFizice.push(sticla);
    Matter.Composite.add(this.engine!.world, sticla);
    return sticla;
  }

  private golesteGeamul(): void {
    Matter.Composite.remove(this.engine!.world, this.sticleFizice);
    this.sticleFizice = [];
    this.culoare.clear();
  }

  private seteazaFaza(faza: Faza): void {
    this.faza = faza;
    this.inceputFaza = performance.now();
  }

  private actualizeazaContor(): void {
    const n = this.sticleFizice.length;
    this.zone.run(() => this.contor.set(n));
  }

  private arataMesaj(text: string): void {
    this.zone.run(() => this.mesaj.set(text));
  }

  // bucla de animație: se oprește singură când toate sticlele stau, nu mai cade nimic și nu e în curs o golire
  private ruleaza(): void {
    if (this.cadru) {
      return;
    }
    const pas = () => {
      Matter.Engine.update(this.engine!, PAS_MS);
      this.deseneaza();
      const inMiscare = this.deCazut > 0
        || this.faza !== 'normal'
        || this.sticleFizice.some(s => !s.isSleeping);
      this.cadru = inMiscare ? requestAnimationFrame(pas) : 0;
    };
    this.cadru = requestAnimationFrame(pas);
  }

  private redimensioneaza(): void {
    const canvas = this.geam().nativeElement;
    const dpr = Math.min(window.devicePixelRatio || 1, 2);
    const latime = Math.max(1, Math.round(canvas.clientWidth * dpr));
    const inaltime = Math.max(1, Math.round(canvas.clientHeight * dpr));
    if (canvas.width !== latime || canvas.height !== inaltime) {
      canvas.width = latime;
      canvas.height = inaltime;
    }
    this.scara = latime / LATIME;
    this.deseneaza();
  }

  private deseneaza(): void {
    const ctx = this.ctx;
    if (!ctx) {
      return;
    }
    ctx.setTransform(1, 0, 0, 1, 0, 0);
    ctx.clearRect(0, 0, ctx.canvas.width, ctx.canvas.height);
    ctx.setTransform(this.scara, 0, 0, this.scara, 0, 0);

    for (const sticla of this.sticleFizice) {
      const c = CULORI[this.culoare.get(sticla.id) ?? 0];
      ctx.save();
      ctx.translate(sticla.position.x, sticla.position.y);
      ctx.rotate(sticla.angle);

      // corpul
      ctx.fillStyle = c.corp;
      ctx.strokeStyle = c.contur;
      ctx.lineWidth = 1.2;
      ctx.beginPath();
      ctx.roundRect(-9, -12, 18, 35, 5);
      ctx.fill();
      ctx.stroke();
      // gâtul și capacul
      ctx.beginPath();
      ctx.roundRect(-4, -20, 8, 9, 2);
      ctx.fill();
      ctx.stroke();
      ctx.fillStyle = c.capac;
      ctx.fillRect(-5, -23, 10, 4);
      // eticheta și reflexia
      ctx.fillStyle = 'rgba(255, 255, 255, 0.55)';
      ctx.fillRect(-9, 2, 18, 8);
      ctx.fillStyle = 'rgba(255, 255, 255, 0.35)';
      ctx.fillRect(-6, -9, 3, 28);

      ctx.restore();
    }

    // reflexiile geamului, peste sticle (ca în desen)
    ctx.fillStyle = 'rgba(255, 255, 255, 0.3)';
    ctx.beginPath();
    ctx.moveTo(34, 0); ctx.lineTo(64, 0); ctx.lineTo(14, INALTIME); ctx.lineTo(0, INALTIME); ctx.lineTo(0, 280);
    ctx.closePath();
    ctx.fill();
    ctx.fillStyle = 'rgba(255, 255, 255, 0.2)';
    ctx.beginPath();
    ctx.moveTo(84, 0); ctx.lineTo(96, 0); ctx.lineTo(46, INALTIME); ctx.lineTo(34, INALTIME);
    ctx.closePath();
    ctx.fill();

    this.deseneazaGolirea(ctx);
  }

  // etapele golirii, peste geam
  private deseneazaGolirea(ctx: CanvasRenderingContext2D): void {
    if (this.faza === 'normal') {
      return;
    }
    const scurs = performance.now() - this.inceputFaza;

    // crăpăturile: se desenează treptat în faza „crapa” și rămân sub perdea
    if (this.faza === 'crapa' || this.faza === 'perdea') {
      const p = this.faza === 'crapa' ? Math.min(1, scurs / (GOLIRE_CRAPA_MS * 0.6)) : 1;
      ctx.strokeStyle = 'rgba(23, 79, 47, 0.9)';
      ctx.lineWidth = 2.2;
      ctx.lineJoin = 'round';
      for (const linie of CRAPATURI) {
        const n = Math.max(2, Math.ceil(linie.length * p));
        ctx.beginPath();
        ctx.moveTo(linie[0][0], linie[0][1]);
        for (let i = 1; i < n; i++) {
          ctx.lineTo(linie[i][0], linie[i][1]);
        }
        ctx.stroke();
      }
    }

    // perdeaua: coboară, stă cât se golește tubul, apoi se ridică
    let acoperire = 0;
    if (this.faza === 'perdea') {
      acoperire = Math.min(1, scurs / GOLIRE_PERDEA_MS);
    } else if (this.faza === 'tub') {
      acoperire = 1;
    } else if (this.faza === 'ridicare') {
      acoperire = Math.max(0, 1 - scurs / GOLIRE_RIDICARE_MS);
    }
    if (acoperire > 0) {
      const h = INALTIME * acoperire;
      ctx.fillStyle = '#b8553a';
      ctx.fillRect(0, 0, LATIME, h);
      ctx.strokeStyle = '#93402a';
      ctx.lineWidth = 3;
      for (let x = 20; x < LATIME; x += 34) {
        ctx.beginPath();
        ctx.moveTo(x, 0);
        ctx.lineTo(x, h);
        ctx.stroke();
      }
      ctx.fillStyle = '#6e2f1f';
      ctx.fillRect(0, Math.max(0, h - 8), LATIME, 8);
    }

    // „BOING!” peste perdea, cât pleacă sticlele pe tub
    if (this.faza === 'tub') {
      const s = 1 + 0.12 * Math.sin(scurs / 70) * Math.max(0, 1 - scurs / 900);
      ctx.save();
      ctx.translate(LATIME / 2, INALTIME / 2);
      ctx.scale(s, s);
      ctx.fillStyle = '#fff7e0';
      ctx.strokeStyle = '#6e2f1f';
      ctx.lineWidth = 6;
      ctx.font = '700 54px Roboto, "Helvetica Neue", Arial, sans-serif';
      ctx.textAlign = 'center';
      ctx.textBaseline = 'middle';
      ctx.strokeText('BOING!', 0, 0);
      ctx.fillText('BOING!', 0, 0);
      ctx.restore();
    }
  }
}

// crăpăturile geamului, în coordonatele geamului (328 × 400)
const CRAPATURI: [number, number][][] = [
  [[164, 40], [150, 95], [176, 140], [158, 200], [184, 250], [168, 320], [190, 380]],
  [[176, 140], [230, 160], [262, 205], [310, 222]],
  [[158, 200], [110, 215], [70, 260], [22, 270]],
  [[184, 250], [222, 290], [240, 345]],
  [[150, 95], [98, 80], [60, 46]]
];
