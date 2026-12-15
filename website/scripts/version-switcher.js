(async () => {
  const root = new URL('.', document.currentScript.src);
  const logo = document.querySelector('header > img');
  if (!logo) return;

  const response = await fetch(new URL('site-versions.json', root));
  if (!response.ok) return;
  const { current, archives } = await response.json();
  const versionPath = location.pathname.slice(root.pathname.length).split('/')[0];
  const active = archives.find(entry => entry.path === versionPath) ?? { label: current, path: '' };

  const row = document.createElement('div');
  row.className = 'site-brand';
  const selector = document.createElement('div');
  selector.className = 'site-version-selector';

  const label = document.createElement('span');
  label.className = 'site-version-label';
  label.setAttribute('aria-hidden', 'true');
  const number = document.createElement('span');
  number.className = 'site-version-number';
  const prefix = document.createElement('span');
  prefix.className = 'site-version-prefix';
  prefix.textContent = 'v';
  const digits = document.createElement('span');
  digits.className = 'site-version-digits';
  const dot = () => {
    const mark = document.createElement('span');
    mark.className = 'site-version-dot';
    mark.textContent = '.';
    return mark;
  };
  prefix.append(dot());
  for (const [index, part] of active.label.split('.').entries()) {
    if (index) digits.append(dot());
    digits.append(part);
  }
  number.append(prefix, digits);
  label.append(number);

  const select = document.createElement('select');
  select.setAttribute('aria-label', 'Website version');
  for (const entry of [{ label: current, path: '' }, ...archives]) {
    select.add(new Option(`v.${entry.label}`, entry.path));
  }
  select.value = active.path;
  select.addEventListener('change', () => {
    const destination = select.value ? `${encodeURIComponent(select.value)}/` : './';
    location.assign(new URL(destination, root));
  });
  window.addEventListener('pageshow', () => {
    select.value = active.path;
  });

  selector.append(label, select);
  logo.before(row);
  row.append(logo, selector);
})().catch(error => console.warn('Could not load website versions', error));
