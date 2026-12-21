"use client";

import { motion, useReducedMotion } from "motion/react";
import { ArrowDownRight, ArrowUpRight, BadgeCheck, CircleCheck, Sparkles } from "lucide-react";

const reveal = {
  hidden: { opacity: 0, y: 22 },
  visible: { opacity: 1, y: 0 },
};

export function LandingHero() {
  const reduceMotion = useReducedMotion();

  return (
    <section className="landing-hero">
      <motion.div
        animate={reduceMotion ? undefined : "visible"}
        initial={reduceMotion ? false : "hidden"}
        transition={{ duration: 0.7, staggerChildren: 0.12 }}
        variants={reveal}
        className="hero-copy"
      >
        <motion.span className="eyebrow-pill" variants={reveal}><Sparkles aria-hidden="true" size={15} /> Finanzas personales, sin enredos</motion.span>
        <motion.h1 variants={reveal}>Tu dinero, claro y en <em>un solo lugar.</em></motion.h1>
        <motion.p className="hero-description" variants={reveal}>Registra tus ingresos y gastos, entiende en qué se va tu dinero y avanza hacia metas que sí puedes cumplir.</motion.p>
        <motion.div className="hero-actions" variants={reveal}>
          <a className="button button-primary button-large" href="/registro">Crea tu cuenta <ArrowUpRight aria-hidden="true" size={18} /></a>
          <a className="button button-quiet button-large" href="#como-funciona">Conoce FinGenius <ArrowDownRight aria-hidden="true" size={18} /></a>
        </motion.div>
        <motion.div className="hero-proof" variants={reveal}>
          <span className="proof-icon"><BadgeCheck aria-hidden="true" size={19} /></span>
          <p><strong>Hecho para tus finanzas en República Dominicana</strong><span>Seguridad, claridad y control en cada paso.</span></p>
        </motion.div>
      </motion.div>

      <motion.div
        animate={reduceMotion ? undefined : { opacity: 1, y: 0, rotate: 0 }}
        className="hero-visual"
        initial={reduceMotion ? false : { opacity: 0, y: 30, rotate: 1.5 }}
        transition={{ duration: 0.85, delay: 0.2, ease: [0.2, 0.75, 0.25, 1] }}
      >
        <div className="hero-visual-orbit orbit-one" />
        <div className="hero-visual-orbit orbit-two" />
        <div className="hero-mini-label"><span className="live-dot" /> Tu resumen, de un vistazo</div>
        <div className="preview-card">
          <div className="preview-card-head"><div><span>Patrimonio neto</span><strong>RD$316,450</strong></div><span className="preview-period">Noviembre <span aria-hidden="true">⌄</span></span></div>
          <div className="preview-change"><span className="change-icon"><ArrowUpRight aria-hidden="true" size={15} /></span><strong>+ RD$12,400</strong><span>este mes</span></div>
          <div aria-label="Gráfico ascendente del saldo" className="preview-chart" role="img">
            <svg viewBox="0 0 540 176" preserveAspectRatio="none">
              <defs><linearGradient id="area-fill" x1="0" y1="0" x2="0" y2="1"><stop offset="0%" stopColor="#2075b7" stopOpacity=".26" /><stop offset="100%" stopColor="#2075b7" stopOpacity="0" /></linearGradient></defs>
              <path d="M0 142 C38 128 51 135 82 119 S128 125 160 104 S204 109 240 83 S291 93 324 68 S365 79 401 51 S456 70 492 35 S523 43 540 20 L540 176 L0 176Z" fill="url(#area-fill)" />
              <path d="M0 142 C38 128 51 135 82 119 S128 125 160 104 S204 109 240 83 S291 93 324 68 S365 79 401 51 S456 70 492 35 S523 43 540 20" fill="none" stroke="#2075b7" strokeWidth="4" strokeLinecap="round" />
              <circle cx="540" cy="20" r="6" fill="#ff9326" stroke="#fff" strokeWidth="3" />
            </svg>
            <div className="chart-labels"><span>Jun</span><span>Jul</span><span>Ago</span><span>Sep</span><span>Oct</span><span>Nov</span></div>
          </div>
          <div className="preview-metrics">
            <div><span className="metric-dot income" /><span>Ingresos</span><strong>RD$85,000</strong></div>
            <div><span className="metric-dot expense" /><span>Gastos</span><strong>RD$52,300</strong></div>
          </div>
          <div className="preview-goal"><div className="goal-icon">✦</div><div><span>Meta: Fondo de emergencia</span><strong>64% completado</strong></div><div className="goal-progress"><span /></div></div>
        </div>
        <motion.div className="floating-note note-safe" animate={reduceMotion ? undefined : { y: [0, -7, 0] }} transition={{ duration: 4.5, repeat: Infinity, ease: "easeInOut" }}><CircleCheck aria-hidden="true" size={19} /><span><strong>Tus datos protegidos</strong><small>Con seguridad en cada paso</small></span></motion.div>
        <motion.div className="floating-note note-savings" animate={reduceMotion ? undefined : { y: [0, 6, 0] }} transition={{ duration: 5.2, repeat: Infinity, ease: "easeInOut", delay: 0.5 }}><span className="savings-mark">RD$</span><span><strong>Vas avanzando</strong><small>Una meta a la vez</small></span></motion.div>
      </motion.div>
    </section>
  );
}

export function LandingSections() {
  const reduceMotion = useReducedMotion();
  const features = [
    { number: "01", title: "Entiende tus movimientos", description: "Mira tus ingresos y gastos con categorías sencillas y un resumen que se entiende de una vez." },
    { number: "02", title: "Ponle fecha a tus metas", description: "Ahorra con objetivos claros, fechas realistas y progreso que puedes seguir." },
    { number: "03", title: "Cuida cada dato", description: "Tu información financiera merece privacidad, control y una capa extra de seguridad." },
  ];

  return (
    <>
      <section className="trust-strip" aria-label="Principios de FinGenius">
        <div><span className="trust-number">01</span><strong>Claridad financiera</strong><span>Tu dinero ordenado para decidir mejor.</span></div>
        <div><span className="trust-number">02</span><strong>Privacidad primero</strong><span>Tú eliges qué compartir y cuándo.</span></div>
        <div><span className="trust-number">03</span><strong>A tu ritmo</strong><span>Pequeños pasos, metas alcanzables.</span></div>
      </section>

      <section className="landing-features" id="como-funciona">
        <motion.div className="section-intro" initial={reduceMotion ? false : "hidden"} whileInView={reduceMotion ? undefined : "visible"} viewport={{ once: true, amount: 0.3 }} transition={{ duration: 0.55 }} variants={reveal}>
          <span className="section-kicker">MENOS RUIDO. MÁS CLARIDAD.</span>
          <h2>Un espacio para tomar mejores decisiones.</h2>
          <p>FinGenius te ayuda a mirar tus finanzas con calma y a decidir qué sigue.</p>
        </motion.div>
        <div className="feature-grid">
          {features.map((feature, index) => (
            <motion.article className="feature-card" initial={reduceMotion ? false : "hidden"} key={feature.number} whileInView={reduceMotion ? undefined : "visible"} viewport={{ once: true, amount: 0.2 }} transition={{ duration: 0.5, delay: index * 0.08 }} variants={reveal}>
              <span className="feature-number">{feature.number}</span>
              <div className={`feature-art feature-art-${index + 1}`} aria-hidden="true"><span /><span /><span /></div>
              <h3>{feature.title}</h3>
              <p>{feature.description}</p>
            </motion.article>
          ))}
        </div>
      </section>

      <section className="landing-cta">
        <div className="cta-spark" aria-hidden="true">✦</div>
        <span className="section-kicker">EMPIEZA CON LO QUE TIENES</span>
        <h2>Tu próximo paso puede ser pequeño.</h2>
        <p>Regístrate y empieza a ver tus finanzas con más claridad.</p>
        <a className="button button-primary button-large" href="/registro">Crear cuenta gratis <ArrowUpRight aria-hidden="true" size={18} /></a>
      </section>
    </>
  );
}
