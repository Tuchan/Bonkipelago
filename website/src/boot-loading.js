const BOOT_ID = "bonkipelago-boot";

function injectBootStyles() {
  if (document.getElementById("bonkipelago-boot-styles")) return;
  const s = document.createElement("style");
  s.id = "bonkipelago-boot-styles";
  s.textContent = `
#${BOOT_ID}{
  position:fixed;
  inset:0;
  z-index:2147483647;
  background:#000;
  opacity:1;
  transition:opacity 1.1s ease;
  pointer-events:auto;
}
#${BOOT_ID}.boot-out{opacity:0;pointer-events:none}
#${BOOT_ID} .boot-box{
  position:absolute;
  bottom:1.25rem;
  left:1.25rem;
  margin:0;
  padding:1rem 1.25rem;
  background:transparent;
  color:#e8e8e0;
  font-family:Alagard,system-ui,sans-serif;
  font-size:2rem;
  line-height:1;
  box-sizing:border-box;
  -webkit-user-select:none;
  user-select:none;
}
`;
  document.head.appendChild(s);
}

function waitCssLink() {
  const link = document.querySelector("link[data-bonkipelago-root-css]");
  if (!link) return Promise.resolve();
  return new Promise((resolve) => {
    const done = () => resolve();
    try {
      if (link.sheet) return done();
    } catch {
      /* ignore */
    }
    link.addEventListener("load", done, { once: true });
    link.addEventListener("error", done, { once: true });
  });
}

async function waitAlagard() {
  if (!document.fonts?.load) return;
  try {
    await document.fonts.load("32px Alagard");
  } catch {
    try {
      await document.fonts.ready;
    } catch {
      /* ignore */
    }
  }
}

function whenWindowLoad() {
  if (document.readyState === "complete") return Promise.resolve();
  return new Promise((r) => window.addEventListener("load", r, { once: true }));
}

function tearDown() {
  document.getElementById("bonkipelago-boot-styles")?.remove();
}

injectBootStyles();

const root = document.createElement("div");
root.id = BOOT_ID;
const box = document.createElement("div");
box.className = "boot-box";
root.appendChild(box);
document.body.appendChild(root);
box.textContent = "Loading...";
document.documentElement.setAttribute("aria-busy", "true");

(async () => {
  await Promise.all([waitCssLink(), waitAlagard()]);

  await whenWindowLoad();

  document.documentElement.classList.add("bonkipelago-revealed");
  document.getElementById("bonkipelago-boot-shell")?.remove();
  document.getElementById("bonkipelago-boot-colors")?.remove();

  root.classList.add("boot-out");
  document.documentElement.removeAttribute("aria-busy");

  let ended = false;
  const finish = () => {
    if (ended) return;
    ended = true;
    clearTimeout(fallback);
    root.remove();
    tearDown();
  };

  const fallback = setTimeout(finish, 1400);
  root.addEventListener(
    "transitionend",
    (e) => {
      if (e.propertyName === "opacity") finish();
    },
    { once: true },
  );
})();