"use client";

import { useEffect, useSyncExternalStore } from "react";

const motionPreferenceEvent = "fingenius-motion-change";

function subscribe(callback: () => void) {
  window.addEventListener(motionPreferenceEvent, callback);
  return () => window.removeEventListener(motionPreferenceEvent, callback);
}

function readPreference() {
  return window.sessionStorage.getItem("fingenius-reduced-motion") === "true";
}

function readServerPreference() {
  return false;
}

export function MotionToggle() {
  const reduced = useSyncExternalStore(subscribe, readPreference, readServerPreference);

  useEffect(() => {
    document.documentElement.dataset.reducedMotion = String(reduced);
  }, [reduced]);

  function toggle() {
    const next = !reduced;
    window.sessionStorage.setItem("fingenius-reduced-motion", String(next));
    document.documentElement.dataset.reducedMotion = String(next);
    window.dispatchEvent(new Event(motionPreferenceEvent));
  }

  return (
    <button aria-pressed={reduced} className="motion-toggle" onClick={toggle} type="button">
      {reduced ? "Activar movimiento" : "Reducir movimiento"}
    </button>
  );
}
