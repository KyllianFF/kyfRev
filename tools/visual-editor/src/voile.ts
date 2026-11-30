// Le voile de la bascule vers Écrire. La page a sa propre fenêtre, que l'application ne peut ni estomper ni recouvrir :
// pour que l'écriture paraisse en fondu enchaîné sur la lecture qu'elle remplace, comme les autres bascules, c'est la page
// qui pose par-dessus son texte l'image de la lecture (le voile), avant de se montrer, puis l'efface en fondu une fois à
// l'écran. Le voile ne prend ni la souris ni le clavier, et ne reste jamais plus que sa patience.

/** La courbe du fondu enchaîné de l’application (CubicEase, EaseInOut) : il part et finit doucement. */
export const FONDU = "cubic-bezier(0.645, 0.045, 0.355, 1)";

/** La classe du voile (page.css n'en a pas besoin : tout est dans son style). */
export const CLASSE_VOILE = "voile-bascule";

/** Le plus long qu'un voile reste posé sans qu'on le lève : au-delà, il s'en va de lui-même. */
export const PATIENCE_VOILE = 3000;

/** Ce dont le voile a besoin de la page : de quoi créer son image, et la poser. */
export interface PageDuVoile {
  creerImage(): ImageDuVoile;
  poser(image: ImageDuVoile): void;
}

/** L'image du voile : son adresse, son style, son décodage, son fondu, et son retrait. */
export interface ImageDuVoile {
  src: string;
  className: string;
  style: { cssText: string; transform: string };
  decode(): Promise<void>;
  animate(images: Keyframe[], rythme: KeyframeAnimationOptions): { finished: Promise<unknown> };
  remove(): void;
}

/** Le style du voile : sur toute la vue, au-dessus du texte, sans prendre ni la souris ni le clavier. */
export const STYLE_VOILE =
  "position:fixed;left:0;top:0;width:100vw;height:100vh;z-index:2147483647;pointer-events:none;user-select:none;margin:0;padding:0;border:0;";

export class Voile {
  private image: ImageDuVoile | null = null;
  private pret: Promise<void> = Promise.resolve();
  private duree = 0;
  private minuterie: ReturnType<typeof setTimeout> | null = null;

  constructor(private readonly page: PageDuVoile) {}

  /** Un voile est posé (pour les essais). */
  get pose(): boolean {
    return this.image !== null;
  }

  /** Pose l'image par-dessus le texte ; elle s'effacera en <duree> millisecondes à <lever>. */
  poser(adresse: string, duree: number): void {
    this.retirer();
    const image = this.page.creerImage();
    image.className = CLASSE_VOILE;
    image.style.cssText = STYLE_VOILE;
    image.src = adresse;
    this.image = image;
    this.duree = Math.max(0, duree);
    this.page.poser(image);
    // Une image qui ne se décode pas ne retient rien : la page se montre sans elle.
    this.pret = image.decode().catch(() => {
      if (this.image === image) this.retirer();
    });
    this.minuterie = setTimeout(() => this.retirer(), PATIENCE_VOILE);
  }

  /** Une fois le voile décodé, et donc dessiné à la prochaine image (rien s'il n'y en a pas). */
  quandPret(): Promise<void> {
    return this.pret;
  }

  /**
   * Décale le voile de haut en bas : le texte n'a pas pu aller tout à fait où l'ancre le voulait (en haut de la fiche),
   * et la lecture glisse d'autant pour le rejoindre ; le voile la suit.
   */
  decaler(pixels: number): void {
    if (this.image !== null) this.image.style.transform = Math.abs(pixels) < 0.5 ? "" : `translateY(${pixels}px)`;
  }

  /** La page est à l'écran : le voile s'efface en fondu, puis s'en va. */
  lever(): void {
    const image = this.image;
    if (image === null) return;
    if (this.duree <= 0) {
      this.retirer();
      return;
    }
    image.animate([{ opacity: 1 }, { opacity: 0 }], { duration: this.duree, easing: FONDU, fill: "forwards" }).finished.then(
      () => {
        if (this.image === image) this.retirer();
      },
      () => {
        if (this.image === image) this.retirer();
      },
    );
  }

  /** Retire le voile d'un coup : un geste dans la page, un autre texte, ou la patience passée. */
  retirer(): void {
    if (this.minuterie !== null) clearTimeout(this.minuterie);
    this.minuterie = null;
    this.image?.remove();
    this.image = null;
    this.pret = Promise.resolve();
  }
}
