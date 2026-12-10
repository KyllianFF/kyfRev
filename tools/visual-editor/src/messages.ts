// Généré depuis VisualMessages.cs : ne pas modifier à la main.

export type VersEditeur =
  | { kind: "load"; text: string; folder: string; drawn: string[] }
  | { kind: "theme"; variables: Record<string, string> }
  | { kind: "sync"; id: number }
  | { kind: "mark"; mark: "bold" | "italic" | "underline" | "strike" | "superscript" | "subscript" | "code" | "formula" }
  | { kind: "heading"; level: number }
  | { kind: "list"; list: "bullets" | "numbers" | "tasks" }
  | { kind: "quote" }
  | { kind: "inOrder" }
  | { kind: "case"; style: "sentence" | "lower" | "upper" | "words" | "invert" | "alternate" | null }
  | { kind: "table"; rows: number; columns: number }
  | { kind: "tableAction"; action: string }
  | { kind: "tableLook"; change: string; value: string | null }
  | { kind: "imageLook"; change: string; value: string | null }
  | { kind: "code"; language: string }
  | { kind: "rule" }
  | { kind: "askFormula" }
  | { kind: "formula"; tex: string; block: boolean; position: number | null }
  | { kind: "askLink" }
  | { kind: "link"; label: string; address: string }
  | { kind: "unlink" }
  | { kind: "clearFormat" }
  | { kind: "color"; color: string | null }
  | { kind: "size"; size: string | null }
  | { kind: "align"; align: "left" | "center" | "right" | "justify" }
  | { kind: "image"; link: string; alternative: string; position: number | null }
  | { kind: "sheetLink"; label: string; address: string }
  | { kind: "replaceWord"; start: number; end: number; text: string }
  | { kind: "replaceExcerpt"; id: number; excerpt: string; text: string }
  | { kind: "undo" }
  | { kind: "redo" }
  | { kind: "focus" }
  | { kind: "goToHeading"; title: string; occurrence: number }
  | { kind: "goToAnchor"; key: string; occurrence: number; rank: number; offset: number }
  | { kind: "askAnchor"; id: number }
  | { kind: "veil"; image: string; duration: number }
  | { kind: "unveil" }
  | { kind: "clipboard"; action: string }
  | { kind: "listOpen"; open: boolean }
  | { kind: "insertDiagram"; language: string; code: string; position: number | null }
  | { kind: "diagram"; language: string; code: string; svg: string | null; image: string | null; editable: boolean }
  | { kind: "deleteBlock"; position: number }
  | { kind: "showBlockCode"; position: number }
  | { kind: "setImageTitle"; position: number; title: string | null }
  | { kind: "page"; width: number; height: number; margin: number }
  | { kind: "pageBreak"; blank: boolean }
  | { kind: "paper"; style: string; step: number }
  | { kind: "goToPage"; page: number }
  | { kind: "crop"; action: string; value: string | null }
  | { kind: "insertExercise"; type: string }
  | { kind: "exercise"; change: string; value: string | null };

export type DepuisEditeur =
  | { kind: "ready" }
  | { kind: "loaded"; top: number }
  | { kind: "anchored"; top: number | null }
  | { kind: "anchor"; id: number; key: string | null; occurrence: number; rank: number; offset: number }
  | { kind: "edited" }
  | { kind: "text"; id: number | null; markdown: string }
  | { kind: "excerpt"; id: number; done: boolean }
  | { kind: "save" }
  | { kind: "tools"; bold: boolean; italic: boolean; underline: boolean; strike: boolean; superscript: boolean; subscript: boolean; link: boolean; heading: number; inCode: boolean; list: "bullets" | "numbers" | "tasks" | null; table: boolean; color: string | null; size: string | null; align: "left" | "center" | "right" | "justify"; canUndo: boolean; canRedo: boolean; tableLook: { header: string; total: boolean; bands: string; lines: string; theme: string; hidden: number | null; width: string; column: number; columnAlign: string | null; sortable: boolean } | null; code: boolean; quote: boolean; imageLook: { position: number; address: string; title: string | null; alt: string; editable: boolean; width: number | null; align: string; crop: string | null; masks: number; shownWidth: number; shownHeight: number; room: number; cropping: boolean; ratio: string } | null; network: { position: number; code: string } | null; inOrder: boolean | null; exercise: { position: number; kind: string; maskLow: number; maskHigh: number; network: number; needs: number; everywhere: boolean; bits: number; digits: number; questions: number; summary: string } | null }
  | { kind: "askLink"; label: string; address: string }
  | { kind: "askFormula"; position: number | null; tex: string; block: boolean }
  | { kind: "linkInput"; query: string | null; start: number; x: number; y: number }
  | { kind: "listKey"; key: string }
  | { kind: "menu"; word: string | null; wordStart: number; hasSelection: boolean; inCode: boolean; inTable: boolean; onLink: boolean; drawingPosition: number | null; drawingLanguage: string | null; drawingCode: string | null; imagePosition: number | null; imageAddress: string | null; imageTitle: string | null; bold: boolean; italic: boolean; underline: boolean; strike: boolean; codePosition: number | null; pageMarkPosition: number | null; pageMarkBlank: boolean; exercisePosition: number | null; selection: string | null; paragraph: string | null }
  | { kind: "assistant"; selection: string | null; paragraph: string | null }
  | { kind: "dropped"; name: string; base64: string | null; position: number | null }
  | { kind: "zoom"; step: number }
  | { kind: "pages"; count: number; current: number }
  | { kind: "askDiagram"; language: string; code: string }
  | { kind: "editDiagram"; language: string; code: string; position: number }
  | { kind: "exerciseSettings" };
