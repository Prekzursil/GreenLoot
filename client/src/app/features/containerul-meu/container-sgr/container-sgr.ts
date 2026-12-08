import {
  Component, ElementRef, NgZone, OnDestroy, afterNextRender, computed, effect, inject, input, untracked, viewChild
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
const PASI_ASEZARE = 360;        // sticlele existente se așază înainte de primul desen
const INTERVAL_CADERE_MS = 380;  // între două sticle noi

@Component({
  selector: 'app-container-sgr',
  templateUrl: './container-sgr.html',
  styleUrl: './container-sgr.scss'
})
export class ContainerSgr implements OnDestroy {
  readonly nume = input('');
  readonly sticle = input(0);
  readonly capacitate = input(100);
  // câte dintre sticle cad acum, animat (cele primite de la ultima vizită)
  readonly sticleNoi = input(0);

  readonly eticheta = computed(() =>
    this.nume() ? `SGR · containerul ${this.nume()}` : 'SGR · containerul tău'
  );

  private readonly geam = viewChild.required<ElementRef<HTMLCanvasElement>>('geam');
  private readonly zone = inject(NgZone);

  private engine?: Matter.Engine;
  private ctx?: CanvasRenderingContext2D;
  private readonly culoare = new Map<number, number>();
  private sticleFizice: Matter.Body[] = [];
  private timere: ReturnType<typeof setTimeout>[] = [];
  private deCazut = 0;
  private cadru = 0;
  private observator?: ResizeObserver;
  private scara = 1;

  constructor() {
    afterNextRender(() => this.zone.runOutsideAngular(() => this.porneste()));

    // datele vin de la API după prima afișare: la orice schimbare, containerul se reface
    effect(() => {
      const total = Math.min(this.sticle(), this.capacitate());
      const noi = Math.min(this.sticleNoi(), total);
      untracked(() => {
        if (this.engine) {
          this.zone.runOutsideAngular(() => this.umple(total, noi));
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
    Matter.Composite.add(this.engine.world, [
      Matter.Bodies.rectangle(LATIME / 2, INALTIME + 25, LATIME + 200, 50, perete),
      Matter.Bodies.rectangle(-25, 0, 50, INALTIME * 3, perete),
      Matter.Bodies.rectangle(LATIME + 25, 0, 50, INALTIME * 3, perete)
    ]);

    this.observator = new ResizeObserver(() => this.redimensioneaza());
    this.observator.observe(canvas);
    this.redimensioneaza();

    this.umple(Math.min(this.sticle(), this.capacitate()), Math.min(this.sticleNoi(), this.sticle()));
  }

  // pune în container `total` sticle; ultimele `noi` cad una câte una, restul sunt deja așezate
  private umple(total: number, noi: number): void {
    const engine = this.engine!;
    cancelAnimationFrame(this.cadru);
    this.cadru = 0;
    this.timere.forEach(clearTimeout);
    this.timere = [];
    this.deCazut = 0;
    Matter.Composite.remove(engine.world, this.sticleFizice);
    this.sticleFizice = [];
    this.culoare.clear();

    // fără animații dacă utilizatorul le-a dezactivat din sistem
    const faraMiscare = window.matchMedia?.('(prefers-reduced-motion: reduce)').matches ?? false;
    const deAnimat = faraMiscare ? 0 : noi;
    const existente = total - deAnimat;

    // sticlele existente pornesc în rânduri de jos în sus, apoi se așază sub gravitație
    const peRand = Math.floor(LATIME / (STICLA_H + 4));
    for (let i = 0; i < existente; i++) {
      const rand = Math.floor(i / peRand);
      const coloana = i % peRand;
      const x = (coloana + 0.5) * (LATIME / peRand) + (Math.random() - 0.5) * 6;
      const y = INALTIME - 12 - rand * (STICLA_L + 3);
      this.adauga(x, y, Math.PI / 2 + (Math.random() - 0.5) * 0.5);
    }
    for (let i = 0; i < PASI_ASEZARE && existente > 0; i++) {
      Matter.Engine.update(engine, PAS_MS);
    }

    this.deseneaza();

    this.deCazut = deAnimat;
    for (let i = 0; i < deAnimat; i++) {
      this.timere.push(setTimeout(() => {
        this.deCazut--;
        const x = STICLA_H / 2 + Math.random() * (LATIME - STICLA_H);
        const sticla = this.adauga(x, -STICLA_H, (Math.random() - 0.5) * 1.2);
        Matter.Body.setAngularVelocity(sticla, (Math.random() - 0.5) * 0.15);
        this.ruleaza();
      }, 450 + i * INTERVAL_CADERE_MS));
    }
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

  // bucla de animație: se oprește singură când toate sticlele stau și nu mai cade nimic
  private ruleaza(): void {
    if (this.cadru) {
      return;
    }
    const pas = () => {
      Matter.Engine.update(this.engine!, PAS_MS);
      this.deseneaza();
      const inMiscare = this.deCazut > 0 || this.sticleFizice.some(s => !s.isSleeping);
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
  }
}
