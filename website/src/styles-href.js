import stylesCssHref from "./styles.css?url";

if (!document.querySelector("link[data-bonkipelago-root-css]")) {
  const link = document.createElement("link");
  link.rel = "stylesheet";
  link.href = stylesCssHref;
  link.dataset.bonkipelagoRootCss = "";
  document.head.prepend(link);
}

export { stylesCssHref };