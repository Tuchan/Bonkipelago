# Website versions

GitHub Pages publishes the current website at the root and frozen release websites in subdirectories. The version selector opens the corresponding page. Switching pages starts with that page's default settings, so export a preset first if you need to keep your current choices.

To add a supported release, add an entry to `archives` in `site-versions.json` with the displayed label, a unique URL-safe path, and the full commit hash of the release website. Use the commit for the release that matches the APWorld and mod. For example, `git rev-parse '0.7.1^{commit}'` prints the commit for an existing tag. Set `current` to the release number for the root site. Commit the manifest change to the publishing branch. The Pages workflow builds each listed commit and publishes all versions together. Keep the commit reachable in the repository so the workflow can retrieve it.

To test the published layout locally, run `npm ci` and then `npm run preview:versions` in `website`. Open the address printed by Vite on the same network. The command builds all versions before starting the preview. To change the selector appearance, edit `scripts/version-switcher.css` and run the command again. Building historical versions installs their locked npm dependencies and requires network access. The ordinary Vite development server serves the current source only. The version selector appears in the assembled production site.

A release stays pinned to its commit until its manifest entry is deliberately changed. The selector and its shared version list are updated on every deployment. A historical website's own configuration and YAML generator are built from the pinned commit. The website is a YAML creator, so players must install the matching APWorld separately.
