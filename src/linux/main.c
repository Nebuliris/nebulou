/* Nébulou pour Linux (X11) : fenêtre de l'animal, souris, fenêtre de réglages.
   L'animal et son comportement viennent de site/js/moteur.js et src/commun/bureau.js, exécutés par QuickJS.
   Les seules touches lues sont les trois touches de volume. Rien n'est envoyé sur le réseau. */
#include <gtk/gtk.h>
#include <gdk/gdkx.h>
#include <cairo-xlib.h>
#include <X11/Xlib.h>
#include <X11/Xutil.h>
#include <X11/keysym.h>
#include <X11/XF86keysym.h>
#include <X11/extensions/XInput2.h>
#include <X11/extensions/Xfixes.h>
#include <X11/extensions/shape.h>
#include <quickjs/quickjs.h>
#include <glib/gstdio.h>
#include <math.h>
#include <string.h>
#include <sys/resource.h>

#define VERSION_APP "2.3.2"
#define MAX_FICHIER (256 * 1024)

/* Fichiers inclus dans le programme */
#define INCLURE(nom, chemin) __asm__(".section .rodata\n.global " #nom "\n" #nom ":\n.incbin \"" chemin "\"\n.byte 0\n.global " #nom "_fin\n" #nom "_fin:\n.previous\n"); extern const char nom[], nom##_fin[];
INCLURE(js_moteur, "site/js/moteur.js")
INCLURE(js_donnees, "site/js/donnees.js")
INCLURE(js_bureau, "src/commun/bureau.js")
INCLURE(img_icone, "sortie/icone.png")

/* ---------- Pont avec la partie commune ---------- */
static JSContext *js; static JSValue B; static double *S, *Etat;

static void erreur_js(const char *ou)
{
    JSValue e = JS_GetException(js); const char *t = JS_ToCString(js, e);
    fprintf(stderr, "Erreur interne (%s) : %s\n", ou, t ? t : "?"); if (t) JS_FreeCString(js, t); JS_FreeValue(js, e);
}
static JSValue appeler(const char *nom, int n, JSValue *v)
{
    JSValue f = JS_GetPropertyStr(js, B, nom), r = JS_Call(js, f, B, n, (JSValueConst *)v);
    JS_FreeValue(js, f); for (int i = 0; i < n; i++) JS_FreeValue(js, v[i]);
    if (JS_IsException(r)) { erreur_js(nom); r = JS_UNDEFINED; }
    return r;
}
static int entier(JSValue v) { int32_t i = 0; if (JS_IsUndefined(v)) return 0; JS_ToInt32(js, &i, v); JS_FreeValue(js, v); return i; }
static char *texte_js(JSValue v) { const char *t = JS_ToCString(js, v); char *r = g_strdup(t ? t : ""); if (t) JS_FreeCString(js, t); JS_FreeValue(js, v); return r; }
static JSValue T(const char *t) { return JS_NewString(js, t); }
static JSValue D(double d) { return JS_NewFloat64(js, d); }
#define APPELER(nom, ...) appeler(nom, sizeof((JSValue[]){__VA_ARGS__}) / sizeof(JSValue), (JSValue[]){__VA_ARGS__})

static double *tableau(const char *nom)
{
    size_t deb, lon, el, total; JSValue v = JS_GetPropertyStr(js, B, nom), b = JS_GetTypedArrayBuffer(js, v, &deb, &lon, &el);
    double *p = (double *)(JS_GetArrayBuffer(js, &total, b) + deb); JS_FreeValue(js, b); JS_FreeValue(js, v); return p;
}
static gboolean preparer_js(void)
{
    JSRuntime *rt = JS_NewRuntime(); JS_SetMemoryLimit(rt, 128 << 20); js = JS_NewContext(rt);
    const struct { const char *nom, *a, *b; } f[] = { { "moteur.js", js_moteur, js_moteur_fin }, { "donnees.js", js_donnees, js_donnees_fin }, { "bureau.js", js_bureau, js_bureau_fin } };
    for (int i = 0; i < 3; i++)
    {
        JSValue r = JS_Eval(js, f[i].a, f[i].b - f[i].a - 1, f[i].nom, JS_EVAL_TYPE_GLOBAL);
        if (JS_IsException(r)) { erreur_js(f[i].nom); return FALSE; }
        JS_FreeValue(js, r);
    }
    B = JS_Eval(js, "B", 1, "b", JS_EVAL_TYPE_GLOBAL); S = tableau("S"); Etat = tableau("etat"); return TRUE;
}

/* ---------- Dessin des formes ---------- */
static void teinte(cairo_t *c, double coul, double a) { int k = (int)coul; cairo_set_source_rgba(c, ((k >> 16) & 255) / 255., ((k >> 8) & 255) / 255., (k & 255) / 255., a); }
static void remplir(cairo_t *c, double a, double coul, double haut, double y0, double y1)
{
    if (haut < 0) { teinte(c, coul, a); cairo_fill(c); return; }
    int h = (int)haut, k = (int)coul; cairo_pattern_t *g = cairo_pattern_create_linear(0, y0, 0, y1);
    cairo_pattern_add_color_stop_rgba(g, 0, ((h >> 16) & 255) / 255., ((h >> 8) & 255) / 255., (h & 255) / 255., a);
    cairo_pattern_add_color_stop_rgba(g, 0.55, ((k >> 16) & 255) / 255., ((k >> 8) & 255) / 255., (k & 255) / 255., a);
    cairo_set_source(c, g); cairo_fill(c); cairo_pattern_destroy(g);
}
static void peindre(cairo_t *c)
{
    int n = (int)S[3], i = 4; cairo_save(c); cairo_translate(c, S[0], S[1]); cairo_scale(c, S[2], S[2]);
    cairo_set_line_cap(c, CAIRO_LINE_CAP_ROUND); cairo_set_line_join(c, CAIRO_LINE_JOIN_ROUND);
    while (i < n)
    {
        const double *f = S + i; int g = (int)f[0]; cairo_new_path(c);
        if (g == 1)
        {
            if (f[8] > 0 && f[9] > 0)
            {
                cairo_save(c); cairo_translate(c, f[6], f[7]); cairo_rotate(c, f[10]); cairo_scale(c, f[8], f[9]); cairo_arc(c, 0, 0, 1, 0, 2 * G_PI); cairo_restore(c);
                remplir(c, f[1], f[2], f[3], f[4], f[5]);
            }
            i += 11;
        }
        else if (g == 2)
        {
            double x1 = f[6], y1 = f[7], r1 = f[8], x2 = f[9], y2 = f[10], r2 = f[11], dx = x2 - x1, dy = y2 - y1, d = sqrt(dx * dx + dy * dy);
            if (d <= fabs(r1 - r2) + 0.01) { if (r1 > r2) cairo_arc(c, x1, y1, MAX(0, r1), 0, 2 * G_PI); else cairo_arc(c, x2, y2, MAX(0, r2), 0, 2 * G_PI); }
            else
            {
                double a = atan2(dy, dx), b = acos((r1 - r2) / d);
                cairo_arc(c, x1, y1, MAX(0, r1), a + b, a - b + 2 * G_PI); cairo_arc(c, x2, y2, MAX(0, r2), a - b, a + b); cairo_close_path(c);
            }
            remplir(c, f[1], f[2], f[3], f[4], f[5]); i += 12;
        }
        else if (g == 3 || g == 4)
        {
            int debut = g == 3 ? 6 : 7, m = (int)f[debut - 1];
            for (int k = 0; k < m; k++) cairo_line_to(c, f[debut + 2 * k], f[debut + 2 * k + 1]);
            if (g == 3) { teinte(c, f[2], f[1]); if (f[4] > 0) cairo_close_path(c); cairo_set_line_width(c, f[3]); cairo_stroke(c); } else { cairo_close_path(c); remplir(c, f[1], f[2], f[3], f[4], f[5]); }
            i += debut + 2 * m;
        }
        else if (g == 5)
        {
            char *t = texte_js(appeler("texte", 0, NULL)); cairo_text_extents_t e; cairo_font_extents_t p;
            cairo_select_font_face(c, "sans-serif", CAIRO_FONT_SLANT_NORMAL, CAIRO_FONT_WEIGHT_BOLD); cairo_set_font_size(c, f[5] * 0.92);
            cairo_text_extents(c, t, &e); cairo_font_extents(c, &p); teinte(c, f[2], f[1]);
            cairo_move_to(c, f[3] - e.width / 2 - e.x_bearing, f[4] + (p.ascent - p.descent) / 2); cairo_show_text(c, t); g_free(t); i += 6;
        }
        else break;
    }
    cairo_restore(c);
}

/* ---------- Fichiers ---------- */
static char *dossier, *dossier_animaux, *fichier_reglages; static guint sauvegarde;
static gboolean enregistrer(gpointer x)
{
    char *t = texte_js(appeler("reglages", 0, NULL)); g_mkdir_with_parents(dossier, 0700);
    if (!g_file_set_contents(fichier_reglages, t, -1, NULL)) fprintf(stderr, "Réglages non enregistrés.\n");
    g_free(t); sauvegarde = 0; return G_SOURCE_REMOVE;
}
static void enregistrer_bientot(void) { if (sauvegarde) g_source_remove(sauvegarde); sauvegarde = g_timeout_add(400, enregistrer, NULL); }

/* Lit un fichier d'animal. Renvoie son id, ou NULL et une explication. */
static char *lire_animal(const char *chemin, char **message, gboolean copier)
{
    GStatBuf st; char *t = NULL, *id = NULL; gsize n; *message = NULL;
    if (g_stat(chemin, &st) != 0) { *message = g_strdup("Le fichier est introuvable."); return NULL; }
    if (!S_ISREG(st.st_mode)) { *message = g_strdup("Déposez un fichier .animal, pas un dossier."); return NULL; }
    if (st.st_size > MAX_FICHIER) { *message = g_strdup("Le fichier est trop gros pour un fichier d'animal (256 Ko au maximum)."); return NULL; }
    if (!g_file_get_contents(chemin, &t, &n, NULL)) { *message = g_strdup("Le fichier est illisible."); return NULL; }
    if (!g_utf8_validate(t, n, NULL)) { g_free(t); *message = g_strdup("Ce n'est pas un fichier d'animal : son contenu n'est pas du texte."); return NULL; }
    JSValue r = APPELER("ajouter", T(t)); const char *j = JS_ToCString(js, r); JSValue o = JS_ParseJSON(js, j, strlen(j), "r"); JS_FreeCString(js, j); JS_FreeValue(js, r);
    JSValue e = JS_GetPropertyStr(js, o, "erreur");
    if (!JS_IsUndefined(e)) *message = texte_js(e);
    else
    {
        id = texte_js(JS_GetPropertyStr(js, o, "id")); char *nom = texte_js(JS_GetPropertyStr(js, o, "nom")); *message = g_strconcat(nom, " a rejoint vos animaux.", NULL); g_free(nom);
        if (copier)
        {
            char *f = g_strconcat(id, ".animal", NULL), *cible = g_build_filename(dossier_animaux, f, NULL); g_mkdir_with_parents(dossier_animaux, 0700);
            if (!g_file_set_contents(cible, t, n, NULL)) { g_free(*message); *message = g_strdup("L'animal est là, mais il n'a pas pu être enregistré pour la prochaine fois."); }
            g_free(f); g_free(cible);
        }
    }
    JS_FreeValue(js, o); g_free(t); return id;
}
static char *charger(void)
{
    char *premiere = NULL; const char *f; GDir *d = g_dir_open(dossier_animaux, 0, NULL);
    if (d)
    {
        while ((f = g_dir_read_name(d))) if (g_str_has_suffix(f, ".animal"))
        {
            char *c = g_build_filename(dossier_animaux, f, NULL), *m, *id = lire_animal(c, &m, FALSE);
            if (!id && !premiere) premiere = g_strconcat("Un animal ajouté n'a pas pu être chargé. ", f, " : ", m, NULL);
            g_free(id); g_free(m); g_free(c);
        }
        g_dir_close(d);
    }
    char *t = NULL; if (g_file_get_contents(fichier_reglages, &t, NULL, NULL) && g_utf8_validate(t, -1, NULL)) JS_FreeValue(js, APPELER("lire", T(t)));
    g_free(t); return premiere;
}

/* ---------- Démarrage avec l'ordinateur ---------- */
static char *chemin_demarrage(void) { return g_build_filename(g_get_user_config_dir(), "autostart", "nebulou.desktop", NULL); }
static gboolean demarrage_actif(void) { char *c = chemin_demarrage(); gboolean r = g_file_test(c, G_FILE_TEST_EXISTS); g_free(c); return r; }
static gboolean regler_demarrage(gboolean oui)
{
    char *c = chemin_demarrage(), *d = g_path_get_dirname(c); gboolean ok;
    if (oui)
    {
        char moi[4096]; ssize_t n = readlink("/proc/self/exe", moi, sizeof moi - 1); moi[MAX(0, n)] = 0;
        GString *q = g_string_new(NULL); // règles d'écriture d'Exec dans un fichier .desktop
        for (char *p = moi; *p; p++) { if (*p == '\\') g_string_append(q, "\\\\\\\\"); else if (strchr("\"`$", *p)) g_string_append_printf(q, "\\\\%c", *p); else if (*p == '%') g_string_append(q, "%%"); else g_string_append_c(q, *p); }
        char *t = g_strdup_printf("[Desktop Entry]\nType=Application\nName=Nébulou\nExec=\"%s\" --discret\n", q->str);
        g_mkdir_with_parents(d, 0700); ok = n > 0 && g_file_set_contents(c, t, -1, NULL); g_free(t); g_string_free(q, TRUE);
    }
    else ok = g_unlink(c) == 0 || !g_file_test(c, G_FILE_TEST_EXISTS);
    g_free(c); g_free(d); return ok;
}

/* Le projet s'appelait Chat Curseur : on reprend les réglages, les animaux ajoutés et le lancement automatique */
static void reprendre_ancien(void)
{
    char *v = g_build_filename(g_get_user_config_dir(), "chat-curseur", NULL), *d = g_build_filename(g_get_user_config_dir(), "autostart", "chat-curseur.desktop", NULL);
    if (g_file_test(v, G_FILE_TEST_IS_DIR) && !g_file_test(dossier, G_FILE_TEST_EXISTS)) g_rename(v, dossier);
    if (g_file_test(d, G_FILE_TEST_EXISTS) && regler_demarrage(TRUE)) g_unlink(d);
    g_free(v); g_free(d);
}

/* ---------- L'animal sur le bureau ---------- */
static Display *dpy; static Window racine, fen; static Visual *visuel; static int profondeur, xi_op, larg, haut; static GC gc; static cairo_surface_t *image; static XImage *ximage;
static gboolean composite, visible, en_pause, simule; static int gauche_droite[32]; static KeyCode touches[3], touche_c;
static int clics; static double molette; static double t0, dernier = -1, dernier_dessus = -10, vu_attente = -1, vu_curseur, voix = -10, dernier_volume; static int ax = -1, ay = -1; static gboolean avant_volume, attend; static long images;
static double sim_x, sim_y; static int sim_b;
static void etat_change(void);
static double maintenant(void) { return g_get_monotonic_time() / 1e6 - t0; }
static int ignorer(Display *d, XErrorEvent *e) { return 0; }

static gboolean preparer_x(void)
{
    if (!(dpy = XOpenDisplay(NULL))) return FALSE;
    racine = DefaultRootWindow(dpy); int n, ev, er, maj = 2, min_ = 1; XVisualInfo vi;
    char nom[32]; g_snprintf(nom, sizeof nom, "_NET_WM_CM_S%d", DefaultScreen(dpy)); composite = XGetSelectionOwner(dpy, XInternAtom(dpy, nom, False)) != None;
    if (composite && XMatchVisualInfo(dpy, DefaultScreen(dpy), 32, TrueColor, &vi)) { visuel = vi.visual; profondeur = 32; }
    else { composite = FALSE; visuel = DefaultVisual(dpy, DefaultScreen(dpy)); profondeur = DefaultDepth(dpy, DefaultScreen(dpy)); if (profondeur < 24) return FALSE; }
    XSetWindowAttributes a = { .override_redirect = True, .colormap = XCreateColormap(dpy, racine, visuel, AllocNone), .border_pixel = 0, .background_pixmap = None };
    fen = XCreateWindow(dpy, racine, -5000, -5000, 1, 1, 0, profondeur, InputOutput, visuel, CWOverrideRedirect | CWColormap | CWBorderPixel | CWBackPixmap, &a);
    XStoreName(dpy, fen, "Nebulou (animal)"); gc = XCreateGC(dpy, fen, 0, NULL);
    XserverRegion r = XFixesCreateRegion(dpy, NULL, 0); XFixesSetWindowShapeRegion(dpy, fen, ShapeInput, 0, 0, r); XFixesDestroyRegion(dpy, r); // les clics traversent l'animal
    if (XQueryExtension(dpy, "XInputExtension", &xi_op, &ev, &er) && XIQueryVersion(dpy, &maj, &min_) == Success)
    {
        unsigned char m[XIMaskLen(XI_LASTEVENT)] = { 0 }; XISetMask(m, XI_RawButtonPress); XIEventMask em = { XIAllMasterDevices, sizeof m, m }; XISelectEvents(dpy, racine, &em, 1);
    }
    unsigned char carte[32]; n = XGetPointerMapping(dpy, carte, 32); for (int i = 0; i < 32; i++) gauche_droite[i] = i < n ? carte[i] : i + 1;
    touches[0] = XKeysymToKeycode(dpy, XF86XK_AudioRaiseVolume); touches[1] = XKeysymToKeycode(dpy, XF86XK_AudioLowerVolume); touches[2] = XKeysymToKeycode(dpy, XF86XK_AudioMute);
    if ((touche_c = XKeysymToKeycode(dpy, XK_c)))
    {
        const unsigned v[] = { 0, LockMask, Mod2Mask, LockMask | Mod2Mask }; for (int i = 0; i < 4; i++) XGrabKey(dpy, touche_c, ControlMask | Mod1Mask | v[i], racine, False, GrabModeAsync, GrabModeAsync);
    }
    XFlush(dpy); return TRUE;
}
static void toile(int l, int h)
{
    if (image && l == larg && h == haut) return;
    if (image) { XDestroyImage(ximage); cairo_surface_destroy(image); }
    larg = l; haut = h; image = cairo_image_surface_create(CAIRO_FORMAT_ARGB32, l, h);
    char *p = malloc((size_t)l * h * 4); ximage = XCreateImage(dpy, visuel, profondeur, ZPixmap, 0, p, l, h, 32, l * 4);
    ximage->byte_order = G_BYTE_ORDER == G_LITTLE_ENDIAN ? LSBFirst : MSBFirst;
}
static void montrer(int x, int y)
{
    cairo_surface_flush(image); unsigned char *src = cairo_image_surface_get_data(image); int pas = cairo_image_surface_get_stride(image);
    for (int j = 0; j < haut; j++) memcpy(ximage->data + j * larg * 4, src + j * pas, larg * 4);
    if (!composite)
    {
        // Bureau sans transparence : la fenêtre prend la forme de l'animal
        int ligne = (larg + 7) / 8; char *bits = g_malloc0((gsize)ligne * haut);
        for (int j = 0; j < haut; j++)
        {
            guint32 *p = (guint32 *)(ximage->data + j * larg * 4);
            for (int i = 0; i < larg; i++) { guint a = p[i] >> 24; if (a > 127) { bits[j * ligne + i / 8] |= 1 << (i % 8); if (a < 255) { guint r = MIN(255, ((p[i] >> 16) & 255) * 255 / a), v = MIN(255, ((p[i] >> 8) & 255) * 255 / a), b = MIN(255, (p[i] & 255) * 255 / a); p[i] = 0xff000000u | r << 16 | v << 8 | b; } } }
        }
        Pixmap m = XCreateBitmapFromData(dpy, fen, bits, larg, haut); XShapeCombineMask(dpy, fen, ShapeBounding, 0, 0, m, ShapeSet); XFreePixmap(dpy, m); g_free(bits);
    }
    XMoveResizeWindow(dpy, fen, x, y, larg, haut);
    if (!visible) { XMapRaised(dpy, fen); visible = TRUE; }
    XPutImage(dpy, fen, gc, ximage, 0, 0, 0, 0, larg, haut); XFlush(dpy); images++;
}
static void basculer_pause(void)
{
    en_pause = !en_pause; if (en_pause && visible) { XUnmapWindow(dpy, fen); XFlush(dpy); visible = FALSE; }
    etat_change();
}
static void evenements(void)
{
    while (XPending(dpy))
    {
        XEvent e; XNextEvent(dpy, &e);
        if (e.type == KeyPress && e.xkey.keycode == touche_c) basculer_pause();
        else if (e.type == MappingNotify) XRefreshKeyboardMapping(&e.xmapping);
        else if (e.type == GenericEvent && e.xcookie.extension == xi_op && XGetEventData(dpy, &e.xcookie))
        {
            int b = ((XIRawEvent *)e.xcookie.data)->detail; if (b >= 1 && b <= 32) b = gauche_droite[b - 1];
            if (b == 1) clics |= 2; else if (b == 3) clics |= 4; else if (b == 2) clics |= 8; else if (b == 4) molette += 1; else if (b == 5) molette -= 1;
            XFreeEventData(dpy, &e.xcookie);
        }
    }
}
static gboolean curseur_attente(void)
{
    XFixesCursorImage *c = XFixesGetCursorImage(dpy); if (!c) return FALSE;
    const char *noms[] = { "watch", "wait", "left_ptr_watch", "progress", "half-busy" }; gboolean r = FALSE;
    for (int i = 0; c->name && i < 5; i++) if (!strcmp(c->name, noms[i])) r = TRUE;
    XFree(c); return r;
}
static gboolean tic(gpointer x)
{
    evenements(); double t = maintenant();
    if (en_pause) { clics = 0; molette = 0; return G_SOURCE_CONTINUE; }
    Window w1, w2; int px, py, a, b; unsigned masque = 0;
    if (simule) { px = sim_x; py = sim_y; masque = sim_b & 1 ? Button1Mask : 0; clics |= sim_b & 14; sim_b &= 1; }
    else if (!XQueryPointer(dpy, racine, &w1, &w2, &px, &py, &a, &b, &masque)) return G_SOURCE_CONTINUE;
    char k[32]; gboolean vol = FALSE;
    if (t - dernier_volume > 0.05) { dernier_volume = t; XQueryKeymap(dpy, k); for (int i = 0; i < 3; i++) if (touches[i] && k[touches[i] / 8] & (1 << touches[i] % 8)) vol = TRUE; } else vol = avant_volume;
    if (t - vu_curseur > 0.1) { vu_curseur = t; if (!curseur_attente()) vu_attente = -1; else if (vu_attente < 0) vu_attente = t; }
    gboolean charge = vu_attente >= 0 && t - vu_attente > 0.12, voc = vol && (!avant_volume || t - voix > 0.45); avant_volume = vol; if (voc) voix = t;
    gboolean change = JS_ToBool(js, appeler("doitDessiner", 0, NULL)) || px != ax || py != ay || clics || molette || voc || charge != attend || (masque & Button1Mask);
    if (!change && t - dernier < Etat[4]) return G_SOURCE_CONTINUE; // au repos, l'image change lentement
    dernier = t; ax = px; ay = py; attend = charge;
    GdkDisplay *gd = gdk_display_get_default(); int ech = 1; GdkRectangle r = { 0, 0, DisplayWidth(dpy, DefaultScreen(dpy)), DisplayHeight(dpy, DefaultScreen(dpy)) };
    GdkMonitor *m = gdk_display_get_monitor(gd, 0); if (m) ech = gdk_monitor_get_scale_factor(m); // sous X11, l'échelle est la même partout
    if ((m = gdk_display_get_monitor_at_point(gd, px / ech, py / ech))) gdk_monitor_get_geometry(m, &r);
    if (m) { r.x *= ech; r.y *= ech; r.width *= ech; r.height *= ech; }
    int bt = (masque & Button1Mask ? 1 : 0) | clics | (charge ? 16 : 0) | (voc ? 32 : 0); double mo = CLAMP(molette, -6, 6); clics = 0; molette = 0;
    if (!entier(APPELER("pas", D(t), D(px), D(py), D(bt), D(mo), D(-1), D(r.x), D(r.y), D(r.x + r.width), D(r.y + r.height), D(ech), D(1)))) return G_SOURCE_CONTINUE;
    toile((int)Etat[2], (int)Etat[3]); cairo_t *c = cairo_create(image); cairo_set_operator(c, CAIRO_OPERATOR_CLEAR); cairo_paint(c); cairo_set_operator(c, CAIRO_OPERATOR_OVER); peindre(c); cairo_destroy(c);
    montrer((int)Etat[0], (int)Etat[1]);
    if (t - dernier_dessus > 1) { dernier_dessus = t; XRaiseWindow(dpy, fen); XFlush(dpy); }
    return G_SOURCE_CONTINUE;
}

/* ---------- Fenêtre de réglages ---------- */
static GtkApplication *app; static GtkWidget *fenetre, *scene, *nom_animal, *grille, *panneau, *marche, *etat, *retirer, *bandeau, *bandeau_texte; static gboolean remplissage; static guint cacher; static double souris_x, souris_y, scene_t; static gboolean souris_dedans; static GtkStatusIcon *icone;
static void remplir_fenetre(gboolean reglages);

static char *champ(JSValue o, const char *n) { return texte_js(JS_GetPropertyStr(js, o, n)); }
static double nombre(JSValue o, const char *n) { double d = 0; JSValue v = JS_GetPropertyStr(js, o, n); JS_ToFloat64(js, &d, v); JS_FreeValue(js, v); return d; }
static gboolean vrai(JSValue o, const char *n) { JSValue v = JS_GetPropertyStr(js, o, n); gboolean r = JS_ToBool(js, v) > 0; JS_FreeValue(js, v); return r; }
static void classe(GtkWidget *w, const char *c) { gtk_style_context_add_class(gtk_widget_get_style_context(w), c); }

static gboolean fin_message(gpointer x) { cacher = 0; if (fenetre) gtk_revealer_set_reveal_child(GTK_REVEALER(bandeau), FALSE); return G_SOURCE_REMOVE; }
static void dire(const char *t, gboolean reste)
{
    if (!fenetre) return;
    gtk_label_set_text(GTK_LABEL(bandeau_texte), t); gtk_revealer_set_reveal_child(GTK_REVEALER(bandeau), TRUE);
    if (cacher) g_source_remove(cacher);
    cacher = reste ? 0 : g_timeout_add(3000 + strlen(t) * 60, fin_message, NULL);
}
static void etat_change(void)
{
    if (!fenetre) return;
    remplissage = TRUE; gtk_switch_set_active(GTK_SWITCH(marche), !en_pause); remplissage = FALSE;
    gtk_label_set_text(GTK_LABEL(etat), en_pause ? "À l'arrêt" : "En marche");
}
static void regler(const char *cle, const char *v) { JS_FreeValue(js, APPELER("regler", T(cle), T(v))); enregistrer_bientot(); if (fenetre) gtk_widget_queue_draw(grille); }

// Le décor de l'aperçu : ciel du crépuscule, lune et collines, dans un cadre arrondi
static void decor(cairo_t *c, double l, double h)
{
    double r = 16; cairo_new_sub_path(c); cairo_arc(c, l - r, r, r, -G_PI / 2, 0); cairo_arc(c, l - r, h - r, r, 0, G_PI / 2); cairo_arc(c, r, h - r, r, G_PI / 2, G_PI); cairo_arc(c, r, r, r, G_PI, 1.5 * G_PI); cairo_close_path(c); cairo_clip(c);
    cairo_pattern_t *g = cairo_pattern_create_linear(0, 0, 0, h); cairo_pattern_add_color_stop_rgb(g, 0, 0.663, 0.612, 0.925); cairo_pattern_add_color_stop_rgb(g, 0.45, 0.804, 0.706, 0.933); cairo_pattern_add_color_stop_rgb(g, 0.85, 0.969, 0.765, 0.812); cairo_set_source(c, g); cairo_paint(c); cairo_pattern_destroy(g);
    teinte(c, 0xFFF3D0, 0.25); cairo_arc(c, l / 2, h * 0.5, h * 0.48, 0, 2 * G_PI); cairo_fill(c); teinte(c, 0xFFF3D0, 1); cairo_arc(c, l / 2, h * 0.5, h * 0.41, 0, 2 * G_PI); cairo_fill(c);
    static const double y[3][4] = { { 0.72, 0.58, 0.9, 0.66 }, { 0.84, 0.68, 0.9, 0.72 }, { 0.86, 0.76, 0.84, 0.8 } }; static const int k[3] = { 0xC3A3E2, 0x927AD3, 0x6A57B5 };
    for (int i = 0; i < 3; i++) { cairo_move_to(c, 0, h * y[i][0]); cairo_curve_to(c, l * 0.3, h * y[i][1], l * 0.6, h * y[i][2], l, h * y[i][3]); cairo_line_to(c, l, h); cairo_line_to(c, 0, h); cairo_close_path(c); teinte(c, k[i], 1); cairo_fill(c); }
}
static gboolean dessiner_scene(GtkWidget *w, cairo_t *c, gpointer x)
{
    double t = maintenant(), dt = CLAMP(t - scene_t, 0.001, 0.1); scene_t = t; cairo_save(c); decor(c, gtk_widget_get_allocated_width(w), gtk_widget_get_allocated_height(w)); cairo_restore(c);
    entier(APPELER("apercu", D(dt), D(gtk_widget_get_allocated_width(w)), D(gtk_widget_get_allocated_height(w)), D(souris_x), D(souris_y), JS_NewBool(js, souris_dedans))); peindre(c); return FALSE;
}
static gboolean bouge_scene(GtkWidget *w, GdkEventMotion *e, gpointer x) { souris_x = e->x; souris_y = e->y; souris_dedans = TRUE; return FALSE; }
static gboolean sort_scene(GtkWidget *w, GdkEventCrossing *e, gpointer x) { souris_dedans = FALSE; return FALSE; }
static gboolean image_scene(GtkWidget *w, GdkFrameClock *h, gpointer x) { if (maintenant() - scene_t > 0.015) gtk_widget_queue_draw(w); return G_SOURCE_CONTINUE; }
static gboolean dessiner_vignette(GtkWidget *w, cairo_t *c, gpointer id)
{
    entier(APPELER("vignette", T(id), D(gtk_widget_get_allocated_width(w)), D(gtk_widget_get_allocated_height(w)))); peindre(c); return FALSE;
}
static void choisir(GtkWidget *w, gpointer id) { JS_FreeValue(js, APPELER("choisir", T(id))); enregistrer_bientot(); remplir_fenetre(TRUE); }
static void essayer(GtkWidget *w, gpointer id) { JS_FreeValue(js, APPELER("essayer", T(id))); }
static void change_marche(GObject *w, GParamSpec *p, gpointer x) { if (!remplissage) basculer_pause(); }
static void change_bascule(GObject *w, GParamSpec *p, gpointer cle) { regler(cle, gtk_switch_get_active(GTK_SWITCH(w)) ? "True" : "False"); }
static void change_demarrage(GObject *w, GParamSpec *p, gpointer x)
{
    gboolean v = gtk_switch_get_active(GTK_SWITCH(w)); if (v == demarrage_actif()) return;
    if (!regler_demarrage(v)) { gtk_switch_set_active(GTK_SWITCH(w), !v); dire("Ce réglage n'a pas pu être enregistré.", FALSE); }
}
static void change_curseur(GtkRange *w, gpointer cle)
{
    char v[G_ASCII_DTOSTR_BUF_SIZE]; double d = round(gtk_range_get_value(w) * 100) / 100; regler(cle, g_ascii_dtostr(v, sizeof v, d));
    char *t = texte_js(APPELER("mesure", T(cle), D(d))); gtk_label_set_text(GTK_LABEL(g_object_get_data(G_OBJECT(w), "mesure")), t); g_free(t);
}
static void prend_couleur(GtkWidget *w, gpointer c) { regler(g_object_get_data(G_OBJECT(w), "cle"), c); remplir_fenetre(TRUE); }
static void autre_couleur(GtkWidget *w, gpointer cle)
{
    GtkWidget *d = gtk_color_chooser_dialog_new("Choisir une couleur", GTK_WINDOW(fenetre)); gtk_color_chooser_set_use_alpha(GTK_COLOR_CHOOSER(d), FALSE);
    const char *v = g_object_get_data(G_OBJECT(w), "valeur"); GdkRGBA c; if (gdk_rgba_parse(&c, v)) gtk_color_chooser_set_rgba(GTK_COLOR_CHOOSER(d), &c);
    char *k = g_strdup(cle); int r = gtk_dialog_run(GTK_DIALOG(d));
    if (r == GTK_RESPONSE_OK) { gtk_color_chooser_get_rgba(GTK_COLOR_CHOOSER(d), &c); char t[8]; g_snprintf(t, 8, "#%02X%02X%02X", (int)(c.red * 255 + .5), (int)(c.green * 255 + .5), (int)(c.blue * 255 + .5)); regler(k, t); }
    gtk_widget_destroy(d); g_free(k); if (r == GTK_RESPONSE_OK) remplir_fenetre(TRUE);
}
static void ajouter_fichier(const char *f)
{
    char *m, *id = lire_animal(f, &m, TRUE);
    if (id) { JS_FreeValue(js, APPELER("choisir", T(id))); enregistrer_bientot(); remplir_fenetre(TRUE); JS_FreeValue(js, APPELER("essayer", T("bond"))); dire(m, FALSE); }
    else { char *b = g_path_get_basename(f), *t = g_strconcat(b, " : ", m, NULL); dire(t, FALSE); g_free(b); g_free(t); }
    g_free(id); g_free(m);
}
static void clic_ajouter(GtkWidget *w, gpointer x)
{
    GtkFileChooserNative *d = gtk_file_chooser_native_new("Ajouter un animal", GTK_WINDOW(fenetre), GTK_FILE_CHOOSER_ACTION_OPEN, "Ajouter", "Annuler");
    GtkFileFilter *f = gtk_file_filter_new(); gtk_file_filter_set_name(f, "Fichier d'animal (*.animal)"); gtk_file_filter_add_pattern(f, "*.animal"); gtk_file_chooser_add_filter(GTK_FILE_CHOOSER(d), f);
    if (gtk_native_dialog_run(GTK_NATIVE_DIALOG(d)) == GTK_RESPONSE_ACCEPT) { char *c = gtk_file_chooser_get_filename(GTK_FILE_CHOOSER(d)); if (c) ajouter_fichier(c); g_free(c); }
    g_object_unref(d);
}
static void clic_retirer(GtkWidget *w, gpointer x)
{
    char *t = texte_js(APPELER("fenetre", T("linux"))); JSValue o = JS_ParseJSON(js, t, strlen(t), "f"); char *id = champ(o, "animal"), *nom = champ(o, "nom");
    if (JS_ToBool(js, APPELER("retirer", T(id))))
    {
        char *f = g_strconcat(id, ".animal", NULL), *c = g_build_filename(dossier_animaux, f, NULL), *m = g_strconcat(nom, " a été retiré.", NULL);
        g_unlink(c); enregistrer_bientot(); remplir_fenetre(TRUE); dire(m, FALSE); g_free(f); g_free(c); g_free(m);
    }
    g_free(id); g_free(nom); g_free(t); JS_FreeValue(js, o);
}
static void depot(GtkWidget *w, GdkDragContext *c, int x, int y, GtkSelectionData *s, guint info, guint t, gpointer d)
{
    char **u = gtk_selection_data_get_uris(s);
    for (int i = 0; u && u[i]; i++) { char *f = g_filename_from_uri(u[i], NULL, NULL); if (f) ajouter_fichier(f); g_free(f); }
    g_strfreev(u); gtk_drag_finish(c, TRUE, FALSE, t);
}
static void quitter(void) { if (sauvegarde) g_source_remove(sauvegarde); enregistrer(NULL); g_application_quit(G_APPLICATION(app)); }

static GtkWidget *etiquette(const char *t, const char *cl) { GtkWidget *l = gtk_label_new(t); gtk_label_set_xalign(GTK_LABEL(l), 0); gtk_label_set_line_wrap(GTK_LABEL(l), TRUE); gtk_label_set_max_width_chars(GTK_LABEL(l), 34); if (cl) classe(l, cl); return l; }
static GtkWidget *ligne(const char *t, gboolean v, GCallback f, const char *cle)
{
    GtkWidget *b = gtk_box_new(GTK_ORIENTATION_HORIZONTAL, 12), *s = gtk_switch_new(), *l = etiquette(t, NULL); gtk_switch_set_active(GTK_SWITCH(s), v); gtk_widget_set_valign(s, GTK_ALIGN_CENTER);
    atk_object_set_name(gtk_widget_get_accessible(s), t); gtk_box_pack_start(GTK_BOX(b), l, TRUE, TRUE, 0); gtk_box_pack_end(GTK_BOX(b), s, FALSE, FALSE, 0);
    g_signal_connect_data(s, "notify::active", f, g_strdup(cle), (GClosureNotify)g_free, 0); return b;
}
static gboolean pastille(GtkWidget *w, cairo_t *c, gpointer coul)
{
    double l = gtk_widget_get_allocated_width(w), h = gtk_widget_get_allocated_height(w); GdkRGBA k; gdk_rgba_parse(&k, coul); cairo_arc(c, l / 2, h / 2, MIN(l, h) / 2 - 1, 0, 2 * G_PI); gdk_cairo_set_source_rgba(c, &k); cairo_fill_preserve(c); cairo_set_source_rgba(c, 0, 0, 0, 0.2); cairo_set_line_width(c, 1); cairo_stroke(c); return FALSE;
}
static GtkWidget *bouton_couleur(const char *cle, const char *nom, const char *c, gboolean on)
{
    GtkWidget *b = *c ? gtk_button_new() : gtk_button_new_with_label("Naturel"); classe(b, "couleur"); if (on) classe(b, "choisi");
    if (*c) { GtkWidget *d = gtk_drawing_area_new(); gtk_widget_set_size_request(d, 20, 20); g_signal_connect_data(d, "draw", G_CALLBACK(pastille), g_strdup(c), (GClosureNotify)g_free, 0); gtk_container_add(GTK_CONTAINER(b), d); char *t = g_strconcat(nom, " ", c, NULL); atk_object_set_name(gtk_widget_get_accessible(b), t); g_free(t); }
    g_object_set_data_full(G_OBJECT(b), "cle", g_strdup(cle), g_free); g_signal_connect_data(b, "clicked", G_CALLBACK(prend_couleur), g_strdup(c), (GClosureNotify)g_free, 0); return b;
}
static void vider(GtkWidget *b) { GList *l = gtk_container_get_children(GTK_CONTAINER(b)); for (GList *e = l; e; e = e->next) gtk_widget_destroy(e->data); g_list_free(l); }

static gboolean remplir_plus_tard(gpointer reglages)
{
    if (!fenetre) return G_SOURCE_REMOVE;
    char *t = texte_js(APPELER("fenetre", T("linux"))); JSValue o = JS_ParseJSON(js, t, strlen(t), "f"); g_free(t);
    char *id = champ(o, "animal"), *nom = champ(o, "nom"); gtk_label_set_text(GTK_LABEL(nom_animal), nom); gtk_widget_set_visible(retirer, vrai(o, "ajoute"));
    vider(grille); JSValue l = JS_GetPropertyStr(js, o, "animaux"); int n = nombre(l, "length");
    for (int i = 0; i < n; i++)
    {
        JSValue a = JS_GetPropertyUint32(js, l, i); char *ai = champ(a, "id"), *an = champ(a, "nom"); GtkWidget *b = gtk_button_new(), *d = gtk_drawing_area_new();
        gtk_widget_set_size_request(d, 58, 54); g_signal_connect_data(d, "draw", G_CALLBACK(dessiner_vignette), g_strdup(ai), (GClosureNotify)g_free, 0); gtk_container_add(GTK_CONTAINER(b), d);
        classe(b, "vignette"); if (!strcmp(ai, id)) classe(b, "choisi"); gtk_widget_set_tooltip_text(b, an); atk_object_set_name(gtk_widget_get_accessible(b), an);
        g_signal_connect_data(b, "clicked", G_CALLBACK(choisir), g_strdup(ai), (GClosureNotify)g_free, 0); gtk_grid_attach(GTK_GRID(grille), b, i % 6, i / 6, 1, 1); g_free(ai); g_free(an); JS_FreeValue(js, a);
    }
    JS_FreeValue(js, l); gtk_widget_show_all(grille);

    GtkAdjustment *adj = gtk_scrolled_window_get_vadjustment(GTK_SCROLLED_WINDOW(gtk_widget_get_ancestor(panneau, GTK_TYPE_SCROLLED_WINDOW))); double pos = gtk_adjustment_get_value(adj);
    vider(panneau); l = JS_GetPropertyStr(js, o, "reglages"); n = nombre(l, "length");
    for (int i = 0; i < n; i++)
    {
        JSValue r = JS_GetPropertyUint32(js, l, i); char *type = champ(r, "type"), *tx = champ(r, "texte"), *cle = champ(r, "cle"); GtkWidget *w = NULL;
        if (!strcmp(type, "titre")) w = etiquette(tx, "titre");
        else if (!strcmp(type, "note")) w = etiquette(tx, "note");
        else if (!strcmp(type, "bascule")) w = ligne(tx, vrai(r, "valeur"), G_CALLBACK(change_bascule), cle);
        else if (!strcmp(type, "demarrage")) w = ligne(tx, demarrage_actif(), G_CALLBACK(change_demarrage), "");
        else if (!strcmp(type, "curseur"))
        {
            double v = nombre(r, "valeur"), a = nombre(r, "min"), b = nombre(r, "max"); char *m = texte_js(APPELER("mesure", T(cle), D(v)));
            GtkWidget *h = gtk_box_new(GTK_ORIENTATION_HORIZONTAL, 8), *val = gtk_label_new(m), *s = gtk_scale_new_with_range(GTK_ORIENTATION_HORIZONTAL, a, b, (b - a) / 40);
            gtk_box_pack_start(GTK_BOX(h), etiquette(tx, NULL), TRUE, TRUE, 0); classe(val, "note"); gtk_box_pack_end(GTK_BOX(h), val, FALSE, FALSE, 0); gtk_scale_set_draw_value(GTK_SCALE(s), FALSE); gtk_range_set_value(GTK_RANGE(s), v); atk_object_set_name(gtk_widget_get_accessible(s), tx);
            g_object_set_data(G_OBJECT(s), "mesure", val); g_signal_connect_data(s, "value-changed", G_CALLBACK(change_curseur), g_strdup(cle), (GClosureNotify)g_free, 0);
            w = gtk_box_new(GTK_ORIENTATION_VERTICAL, 2); gtk_box_pack_start(GTK_BOX(w), h, FALSE, FALSE, 0); gtk_box_pack_start(GTK_BOX(w), s, FALSE, FALSE, 0); g_free(m);
        }
        else if (!strcmp(type, "couleur"))
        {
            char *v = champ(r, "valeur"); JSValue p = JS_GetPropertyStr(js, r, "palette"); int np = nombre(p, "length"); gboolean connue = !*v;
            GtkWidget *f = gtk_flow_box_new(); gtk_flow_box_set_selection_mode(GTK_FLOW_BOX(f), GTK_SELECTION_NONE); gtk_flow_box_set_max_children_per_line(GTK_FLOW_BOX(f), 9); gtk_flow_box_set_homogeneous(GTK_FLOW_BOX(f), FALSE);
            if (vrai(r, "naturel")) gtk_container_add(GTK_CONTAINER(f), bouton_couleur(cle, tx, "", !*v));
            for (int k = 0; k < np; k++) { char *c = texte_js(JS_GetPropertyUint32(js, p, k)); gboolean on = !strcmp(c, v); connue |= on; gtk_container_add(GTK_CONTAINER(f), bouton_couleur(cle, tx, c, on)); g_free(c); }
            if (!connue) gtk_container_add(GTK_CONTAINER(f), bouton_couleur(cle, tx, v, TRUE));
            GtkWidget *b = gtk_button_new_with_label("Autre…"); classe(b, "couleur"); g_object_set_data_full(G_OBJECT(b), "valeur", g_strdup(v), g_free); g_signal_connect_data(b, "clicked", G_CALLBACK(autre_couleur), g_strdup(cle), (GClosureNotify)g_free, 0); gtk_container_add(GTK_CONTAINER(f), b);
            for (GList *e = gtk_container_get_children(GTK_CONTAINER(f)), *q = e; q || (g_list_free(e), 0); q = q->next) gtk_widget_set_can_focus(q->data, FALSE);
            w = gtk_box_new(GTK_ORIENTATION_VERTICAL, 4); gtk_box_pack_start(GTK_BOX(w), etiquette(tx, NULL), FALSE, FALSE, 0); gtk_box_pack_start(GTK_BOX(w), f, FALSE, FALSE, 0); JS_FreeValue(js, p); g_free(v);
        }
        if (w) gtk_box_pack_start(GTK_BOX(panneau), w, FALSE, FALSE, 0);
        g_free(type); g_free(tx); g_free(cle); JS_FreeValue(js, r);
    }
    GtkWidget *q = gtk_button_new_with_label("Quitter Nébulou"); gtk_widget_set_halign(q, GTK_ALIGN_START); g_signal_connect(q, "clicked", G_CALLBACK(quitter), NULL); gtk_box_pack_start(GTK_BOX(panneau), q, FALSE, FALSE, 4);
    gtk_widget_show_all(panneau); gtk_adjustment_set_value(adj, pos); JS_FreeValue(js, l); JS_FreeValue(js, o); g_free(id); g_free(nom); return G_SOURCE_REMOVE;
}
// Les boutons se reconstruisent après la fin de leur propre clic
static void remplir_fenetre(gboolean reglages) { g_idle_add(remplir_plus_tard, GINT_TO_POINTER(reglages)); }
static void fermee(GtkWidget *w, gpointer x) { fenetre = NULL; if (cacher) { g_source_remove(cacher); cacher = 0; } }

static GdkPixbuf *image_icone(void)
{
    GInputStream *s = g_memory_input_stream_new_from_data(img_icone, img_icone_fin - img_icone - 1, NULL); GdkPixbuf *p = gdk_pixbuf_new_from_stream(s, NULL, NULL); g_object_unref(s); return p;
}
static void ouvrir(void)
{
    if (fenetre) { gtk_window_present(GTK_WINDOW(fenetre)); return; }
    fenetre = gtk_application_window_new(app); gtk_window_set_title(GTK_WINDOW(fenetre), "Nébulou"); gtk_window_set_default_size(GTK_WINDOW(fenetre), 900, 640); GdkPixbuf *p = image_icone(); if (p) { gtk_window_set_icon(GTK_WINDOW(fenetre), p); g_object_unref(p); }
    GtkWidget *tout = gtk_box_new(GTK_ORIENTATION_VERTICAL, 0), *corps = gtk_box_new(GTK_ORIENTATION_HORIZONTAL, 14), *g = gtk_box_new(GTK_ORIENTATION_VERTICAL, 10); gtk_container_add(GTK_CONTAINER(fenetre), tout);
    bandeau = gtk_revealer_new(); bandeau_texte = etiquette("", NULL); gtk_label_set_max_width_chars(GTK_LABEL(bandeau_texte), 90); GtkWidget *bb = gtk_box_new(GTK_ORIENTATION_HORIZONTAL, 0); classe(bb, "bandeau"); gtk_box_pack_start(GTK_BOX(bb), bandeau_texte, TRUE, TRUE, 0); gtk_container_add(GTK_CONTAINER(bandeau), bb);
    gtk_box_pack_start(GTK_BOX(tout), bandeau, FALSE, FALSE, 0); gtk_box_pack_start(GTK_BOX(tout), corps, TRUE, TRUE, 0); gtk_container_set_border_width(GTK_CONTAINER(corps), 14);

    GtkWidget *tete = gtk_box_new(GTK_ORIENTATION_HORIZONTAL, 10); nom_animal = etiquette("", "nom"); marche = gtk_switch_new(); gtk_widget_set_valign(marche, GTK_ALIGN_CENTER); etat = gtk_label_new(""); atk_object_set_name(gtk_widget_get_accessible(marche), "Animal en marche");
    gtk_box_pack_start(GTK_BOX(tete), nom_animal, TRUE, TRUE, 0); gtk_box_pack_end(GTK_BOX(tete), marche, FALSE, FALSE, 0); gtk_box_pack_end(GTK_BOX(tete), etat, FALSE, FALSE, 0); g_signal_connect(marche, "notify::active", G_CALLBACK(change_marche), NULL);
    scene = gtk_drawing_area_new(); gtk_widget_set_size_request(scene, 420, 240); gtk_widget_add_events(scene, GDK_POINTER_MOTION_MASK | GDK_LEAVE_NOTIFY_MASK); g_signal_connect(scene, "draw", G_CALLBACK(dessiner_scene), NULL); g_signal_connect(scene, "motion-notify-event", G_CALLBACK(bouge_scene), NULL); g_signal_connect(scene, "leave-notify-event", G_CALLBACK(sort_scene), NULL); gtk_widget_add_tick_callback(scene, image_scene, NULL, NULL);
    GtkWidget *cadre = gtk_event_box_new(); classe(cadre, "carte"); gtk_container_add(GTK_CONTAINER(cadre), scene);
    GtkWidget *es = gtk_box_new(GTK_ORIENTATION_HORIZONTAL, 4); gtk_box_set_homogeneous(GTK_BOX(es), TRUE); char *t = texte_js(APPELER("fenetre", T("linux"))); JSValue o = JS_ParseJSON(js, t, strlen(t), "f"), l = JS_GetPropertyStr(js, o, "essais"); g_free(t);
    for (int i = 0, n = nombre(l, "length"); i < n; i++) { JSValue e = JS_GetPropertyUint32(js, l, i); char *a = texte_js(JS_GetPropertyUint32(js, e, 0)), *b = texte_js(JS_GetPropertyUint32(js, e, 1)); GtkWidget *w = gtk_button_new_with_label(b); classe(w, "essai"); g_signal_connect_data(w, "clicked", G_CALLBACK(essayer), a, (GClosureNotify)g_free, 0); gtk_box_pack_start(GTK_BOX(es), w, TRUE, TRUE, 0); g_free(b); JS_FreeValue(js, e); }
    JS_FreeValue(js, l); JS_FreeValue(js, o);
    grille = gtk_grid_new(); gtk_grid_set_column_homogeneous(GTK_GRID(grille), TRUE); gtk_grid_set_row_spacing(GTK_GRID(grille), 4); gtk_grid_set_column_spacing(GTK_GRID(grille), 4); GtkWidget *sg = gtk_scrolled_window_new(NULL, NULL); gtk_scrolled_window_set_policy(GTK_SCROLLED_WINDOW(sg), GTK_POLICY_NEVER, GTK_POLICY_AUTOMATIC); gtk_container_add(GTK_CONTAINER(sg), grille);
    GtkWidget *pied = gtk_box_new(GTK_ORIENTATION_HORIZONTAL, 8), *aj = gtk_button_new_with_label("Ajouter un animal…"); retirer = gtk_button_new_with_label("Retirer"); gtk_widget_set_no_show_all(retirer, TRUE); g_signal_connect(aj, "clicked", G_CALLBACK(clic_ajouter), NULL); g_signal_connect(retirer, "clicked", G_CALLBACK(clic_retirer), NULL); gtk_box_pack_start(GTK_BOX(pied), aj, FALSE, FALSE, 0); gtk_box_pack_start(GTK_BOX(pied), retirer, FALSE, FALSE, 0);
    gtk_box_pack_start(GTK_BOX(g), tete, FALSE, FALSE, 0); gtk_box_pack_start(GTK_BOX(g), cadre, FALSE, FALSE, 0); gtk_box_pack_start(GTK_BOX(g), es, FALSE, FALSE, 0); gtk_box_pack_start(GTK_BOX(g), sg, TRUE, TRUE, 0); gtk_box_pack_start(GTK_BOX(g), pied, FALSE, FALSE, 0);
    GtkWidget *s = gtk_scrolled_window_new(NULL, NULL); gtk_scrolled_window_set_policy(GTK_SCROLLED_WINDOW(s), GTK_POLICY_NEVER, GTK_POLICY_AUTOMATIC); classe(s, "carte"); panneau = gtk_box_new(GTK_ORIENTATION_VERTICAL, 10); gtk_container_set_border_width(GTK_CONTAINER(panneau), 14); gtk_widget_set_size_request(panneau, 372, -1); gtk_container_add(GTK_CONTAINER(s), panneau);
    gtk_box_pack_start(GTK_BOX(corps), g, TRUE, TRUE, 0); gtk_box_pack_start(GTK_BOX(corps), s, FALSE, TRUE, 0);
    gtk_drag_dest_set(fenetre, GTK_DEST_DEFAULT_ALL, NULL, 0, GDK_ACTION_COPY); gtk_drag_dest_add_uri_targets(fenetre); g_signal_connect(fenetre, "drag-data-received", G_CALLBACK(depot), NULL); g_signal_connect(fenetre, "destroy", G_CALLBACK(fermee), NULL);
    etat_change(); remplir_plus_tard(NULL); gtk_widget_show_all(fenetre); gtk_window_present(GTK_WINDOW(fenetre));
    if (g_getenv("WAYLAND_DISPLAY")) dire("Votre session utilise Wayland, qui cache la position de la souris aux applications. L'animal ne la suit qu'au-dessus de certains logiciels. Pour qu'il la suive partout, choisissez une session X11 (ou Xorg) à la connexion, si votre système en propose une.", TRUE);
}

/* ---------- Icône et menu ---------- */
static void menu(GtkStatusIcon *i, guint b, guint t, gpointer x)
{
    GtkWidget *m = gtk_menu_new(), *a = gtk_menu_item_new_with_label("Ouvrir Nébulou"), *p = gtk_menu_item_new_with_label(en_pause ? "Reprendre" : "Mettre en pause"), *q = gtk_menu_item_new_with_label("Quitter");
    g_signal_connect(a, "activate", G_CALLBACK(ouvrir), NULL); g_signal_connect(p, "activate", G_CALLBACK(basculer_pause), NULL); g_signal_connect(q, "activate", G_CALLBACK(quitter), NULL);
    gtk_menu_shell_append(GTK_MENU_SHELL(m), a); gtk_menu_shell_append(GTK_MENU_SHELL(m), p); gtk_menu_shell_append(GTK_MENU_SHELL(m), q); gtk_widget_show_all(m); gtk_menu_popup_at_pointer(GTK_MENU(m), NULL);
}

/* ---------- Lancement ---------- */
static gboolean lancee; static char *premiere_erreur;
static void lancer(void)
{
    if (lancee) return;
    lancee = TRUE; g_application_hold(G_APPLICATION(app)); g_object_set(gtk_settings_get_default(), "gtk-application-prefer-dark-theme", FALSE, NULL);
    GtkCssProvider *css = gtk_css_provider_new(); gtk_css_provider_load_from_data(css,
        "window,dialog{background-color:#CDB4EE;background-image:linear-gradient(to bottom,#A99CEC,#CDB4EE 38%,#F7C3CF 70%,#FFDCC2);color:#2C1F4A} label{color:#2C1F4A} tooltip,tooltip.background{background-color:#2C1F4A;background-image:none} tooltip label{color:#FFFFFF} .carte{background-color:#FFF6EC;border-radius:16px} .nom{font-size:22px;font-weight:800} .titre{font-size:16px;font-weight:800;margin-top:8px} .note{color:#5D4E80;font-size:12px}"
        ".bandeau{background-color:#2C1F4A;padding:10px 16px} .bandeau label{color:#FFFFFF} button.vignette,button.couleur,button.essai{background-image:none;background-color:transparent;box-shadow:none;border:2px solid transparent;border-radius:12px;padding:2px;min-width:0;min-height:0}"
        "button.essai{background-color:#FFF6EC;padding:7px 2px;font-size:12px} button.couleur{padding:4px} button.vignette:hover,button.couleur:hover,button.essai:hover{background-color:#EBE1FA} button.choisi{border-color:#2C1F4A;background-color:#FFF6EC} button:focus{outline:2px solid #2C1F4A}"
        "switch:checked{background-color:#F0565F;background-image:none;border-color:#F0565F} scale highlight{background-color:#FF6F73;background-image:none;border-color:#FF6F73}", -1, NULL);
    gtk_style_context_add_provider_for_screen(gdk_screen_get_default(), GTK_STYLE_PROVIDER(css), GTK_STYLE_PROVIDER_PRIORITY_APPLICATION); g_object_unref(css);
    premiere_erreur = charger(); if (demarrage_actif()) regler_demarrage(TRUE); // suit l'application si on l'a déplacée
    if (!preparer_x()) { fprintf(stderr, "Nébulou a besoin d'un écran X11.\n"); exit(1); }
    g_timeout_add_full(G_PRIORITY_DEFAULT, 13, tic, NULL, NULL);
    G_GNUC_BEGIN_IGNORE_DEPRECATIONS GdkPixbuf *p = image_icone();
    if (p) { icone = gtk_status_icon_new_from_pixbuf(p); gtk_status_icon_set_tooltip_text(icone, "Nébulou"); g_signal_connect(icone, "activate", G_CALLBACK(ouvrir), NULL); g_signal_connect(icone, "popup-menu", G_CALLBACK(menu), NULL); g_object_unref(p); }
    G_GNUC_END_IGNORE_DEPRECATIONS
}
static int commande(GApplication *a, GApplicationCommandLine *l, gpointer x)
{
    int n; char **v = g_application_command_line_get_arguments(l, &n); gboolean d = FALSE; for (int i = 1; i < n; i++) if (!strcmp(v[i], "--discret")) d = TRUE;
    g_strfreev(v); lancer(); if (!d) ouvrir();
    if (premiere_erreur && fenetre) { dire(premiere_erreur, FALSE); g_free(premiere_erreur); premiere_erreur = NULL; }
    return 0;
}

/* ---------- Contrôles ---------- */
static int planche(const char *f)
{
    const char *an[] = { "assis", "marche", "course", "patte-droite", "accroche", "boule", "etourdi", "ronron", "dort", "miaule" }; char *t = texte_js(APPELER("fenetre", T("linux"))); JSValue o = JS_ParseJSON(js, t, strlen(t), "f"), l = JS_GetPropertyStr(js, o, "animaux");
    cairo_surface_t *s = cairo_image_surface_create(CAIRO_FORMAT_ARGB32, 10 * 130, 16 * 110); cairo_t *c = cairo_create(s); cairo_set_source_rgb(c, 0.94, 0.93, 0.92); cairo_paint(c);
    for (int i = 0; i < 16; i++) { JSValue a = JS_GetPropertyUint32(js, l, i); char *id = champ(a, "id"); for (int k = 0; k < 10; k++) { if (entier(APPELER("figer", T(id), T(an[k]), D(0.35), D(k % 2 ? 135 : 45), D(k * 130 + 65), D(i * 110 + 92), D(0.72))) < 50) return 1; peindre(c); } g_free(id); JS_FreeValue(js, a); }
    int r = cairo_surface_write_to_png(s, f) != CAIRO_STATUS_SUCCESS; cairo_destroy(c); cairo_surface_destroy(s); return r;
}
static double cpu(void) { struct rusage u; getrusage(RUSAGE_SELF, &u); return u.ru_utime.tv_sec + u.ru_stime.tv_sec + (u.ru_utime.tv_usec + u.ru_stime.tv_usec) / 1e6; }
static void tourner(double duree, gboolean bouge, const char *nom)
{
    double d = maintenant(), c = cpu(); long n = images;
    while (maintenant() - d < duree) { if (bouge) { double t = maintenant(); sim_x = 640 + 400 * sin(t * 1.6); sim_y = 400 + 150 * sin(t * 2.3); } g_main_context_iteration(NULL, TRUE); }
    printf("%s : %.1f %% d'un coeur, %.0f images/s\n", nom, (cpu() - c) / (maintenant() - d) * 100, (images - n) / (maintenant() - d)); fflush(stdout);
}

int main(int argc, char **argv)
{
    g_setenv("GDK_BACKEND", "x11", TRUE); t0 = g_get_monotonic_time() / 1e6;
    if (argc > 1 && !strcmp(argv[1], "--version")) { puts("Nébulou " VERSION_APP); return 0; }
    dossier = g_build_filename(g_get_user_config_dir(), "nebulou", NULL); dossier_animaux = g_build_filename(dossier, "animaux", NULL); fichier_reglages = g_build_filename(dossier, "reglages.txt", NULL);
    if (!preparer_js()) return 1;
    if (argc > 2 && !strcmp(argv[1], "--planche")) return planche(argv[2]);
    if (!g_getenv("DISPLAY")) { fprintf(stderr, "Nébulou a besoin d'un écran X11 ou de XWayland.\n"); return 1; }
    XSetErrorHandler(ignorer); // une fenêtre voisine qui disparaît ne doit pas arrêter l'animal
    if (argc > 1 && !strcmp(argv[1], "--mesure"))
    {
        gtk_init(&argc, &argv); if (!preparer_x()) return 1;
        simule = TRUE; g_timeout_add(13, tic, NULL); tourner(1, TRUE, "départ"); tourner(6, TRUE, "en mouvement"); tourner(1.5, FALSE, "transition"); tourner(2.5, FALSE, "assis"); tourner(6, FALSE, "transition"); tourner(5, FALSE, "endormi"); return 0;
    }
    reprendre_ancien();
    app = gtk_application_new("fr.nebuliris.Nebulou", G_APPLICATION_HANDLES_COMMAND_LINE); g_signal_connect(app, "command-line", G_CALLBACK(commande), NULL);
    int r = g_application_run(G_APPLICATION(app), argc, argv); if (dpy) XCloseDisplay(dpy); return r;
}
