import { defineConfig, type Plugin, runnerImport } from "vite";

/**
 * Les illustrations des types d'équipements, écrites à côté du dessin : l'application montre celle d'un équipement sur sa
 * carte (34D) sans ouvrir l'éditeur. Elles viennent du catalogue de l'îlot à chaque construction : rien à recopier. Le
 * module est lu par Vite lui-même, comme le reste de l'îlot.
 */
const illustrations = (): Plugin => ({
  name: "kyfrev-illustrations",
  async generateBundle() {
    const { module } = await runnerImport<typeof import("./src/lib/topologie/vignettes")>("./src/lib/topologie/vignettes.ts", { configFile: false });
    this.emitFile({ type: "asset", fileName: "illustrations.json", source: `${JSON.stringify(module.illustrationsDesTypes(), null, 1)}\n` });
  },
});

// Le dessin seul, d'un seul tenant : la page cachée des dessins le charge comme un script classique, à côté de Mermaid.
export default defineConfig({
  publicDir: false,
  define: { "process.env.NODE_ENV": JSON.stringify("production") },
  plugins: [illustrations()],
  build: {
    target: "es2022",
    outDir: "../../src/KyfRev.Presentation.Wpf/Schemas/Web",
    emptyOutDir: false,
    sourcemap: false,
    reportCompressedSize: false,
    lib: {
      entry: "src/reseau.ts",
      formats: ["iife"],
      name: "kyfRevDessinReseau",
      fileName: () => "reseau.js",
    },
  },
});
