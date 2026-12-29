/* Nébulou pour Mac : fenêtre de l'animal, souris, fenêtre de réglages.
   L'animal et son comportement viennent de site/js/moteur.js et src/commun/bureau.js, exécutés par JavaScriptCore.
   Aucune autorisation n'est demandée : seules la souris et le niveau du volume sont lus. Rien n'est envoyé sur le réseau. */
#import <Cocoa/Cocoa.h>
#import <JavaScriptCore/JavaScriptCore.h>
#import <CoreAudio/CoreAudio.h>
#import <CoreText/CoreText.h>
#import <Carbon/Carbon.h>
#import <UniformTypeIdentifiers/UniformTypeIdentifiers.h>
#include <sys/resource.h>

static const unsigned long long MaxFichier = 256 * 1024;

/* ---------- Pont avec la partie commune ---------- */
static JSContext *js; static JSValue *B; static const double *S, *Etat;
static const double *Tableau(NSString *nom)
{
    JSObjectRef o = JSValueToObject(js.JSGlobalContextRef, B[nom].JSValueRef, NULL);
    return (const double *)JSObjectGetTypedArrayBytesPtr(js.JSGlobalContextRef, o, NULL);
}
static BOOL PreparerJS(void)
{
    js = [[JSContext alloc] init];
    js.exceptionHandler = ^(JSContext *c, JSValue *e) { NSLog(@"Erreur interne : %@ (%@)", e, e[@"stack"]); };
    for (NSString *f in @[ @"moteur", @"donnees", @"bureau" ])
    {
        NSString *t = [NSString stringWithContentsOfFile:[NSBundle.mainBundle pathForResource:f ofType:@"js"] encoding:NSUTF8StringEncoding error:NULL];
        if (!t) { NSLog(@"Fichier manquant : %@.js", f); return NO; }
        [js evaluateScript:t withSourceURL:[NSURL URLWithString:[f stringByAppendingString:@".js"]]];
    }
    B = [js evaluateScript:@"B"]; if (!B.isObject) return NO;
    S = Tableau(@"S"); Etat = Tableau(@"etat"); return S && Etat;
}
static JSValue *Appeler(NSString *f, NSArray *a) { return [B invokeMethod:f withArguments:a]; }
static NSDictionary *Contenu(void)
{
    NSData *d = [[Appeler(@"fenetre", @[ @"mac" ]) toString] dataUsingEncoding:NSUTF8StringEncoding];
    return [NSJSONSerialization JSONObjectWithData:d options:0 error:NULL];
}

/* ---------- Dessin des formes ---------- */
static CGColorRef Teinte(double coul, double a) CF_RETURNS_RETAINED;
static CGColorRef Teinte(double coul, double a) { int k = (int)coul; return CGColorCreateSRGB(((k >> 16) & 255) / 255., ((k >> 8) & 255) / 255., (k & 255) / 255., a); }
static void Remplir(CGContextRef c, double a, double coul, double haut, double y0, double y1)
{
    CGColorRef bas = Teinte(coul, a);
    if (haut < 0) { CGContextSetFillColorWithColor(c, bas); CGContextFillPath(c); CGColorRelease(bas); return; }
    static CGColorSpaceRef espace; if (!espace) espace = CGColorSpaceCreateWithName(kCGColorSpaceSRGB);
    CGColorRef h = Teinte(haut, a); const void *v[] = { h, bas }; CGFloat p[] = { 0, 0.55 };
    CFArrayRef l = CFArrayCreate(NULL, v, 2, &kCFTypeArrayCallBacks); CGGradientRef g = CGGradientCreateWithColors(espace, l, p);
    CGContextSaveGState(c); CGContextClip(c); CGContextDrawLinearGradient(c, g, CGPointMake(0, y0), CGPointMake(0, y1), kCGGradientDrawsBeforeStartLocation | kCGGradientDrawsAfterEndLocation); CGContextRestoreGState(c);
    CGGradientRelease(g); CFRelease(l); CGColorRelease(h); CGColorRelease(bas);
}
// Le contexte a son origine en haut à gauche, comme les coordonnées du moteur
static void Peindre(CGContextRef c)
{
    int n = (int)S[3], i = 4; CGContextSaveGState(c); CGContextTranslateCTM(c, S[0], S[1]); CGContextScaleCTM(c, S[2], S[2]);
    CGContextSetLineCap(c, kCGLineCapRound); CGContextSetLineJoin(c, kCGLineJoinRound);
    while (i < n)
    {
        const double *f = S + i; int g = (int)f[0]; CGContextBeginPath(c);
        if (g == 1)
        {
            if (f[8] > 0 && f[9] > 0)
            {
                CGAffineTransform t = CGAffineTransformScale(CGAffineTransformRotate(CGAffineTransformMakeTranslation(f[6], f[7]), f[10]), f[8], f[9]);
                CGMutablePathRef p = CGPathCreateMutable(); CGPathAddEllipseInRect(p, &t, CGRectMake(-1, -1, 2, 2)); CGContextAddPath(c, p); CGPathRelease(p);
                Remplir(c, f[1], f[2], f[3], f[4], f[5]);
            }
            i += 11;
        }
        else if (g == 2)
        {
            double x1 = f[6], y1 = f[7], r1 = MAX(0, f[8]), x2 = f[9], y2 = f[10], r2 = MAX(0, f[11]), dx = x2 - x1, dy = y2 - y1, d = sqrt(dx * dx + dy * dy);
            if (d <= fabs(r1 - r2) + 0.01) { if (r1 > r2) CGContextAddArc(c, x1, y1, r1, 0, 2 * M_PI, 0); else CGContextAddArc(c, x2, y2, r2, 0, 2 * M_PI, 0); }
            else
            {
                double a = atan2(dy, dx), b = acos((r1 - r2) / d);
                CGContextAddArc(c, x1, y1, r1, a + b, a - b + 2 * M_PI, 0); CGContextAddArc(c, x2, y2, r2, a - b, a + b, 0); CGContextClosePath(c);
            }
            Remplir(c, f[1], f[2], f[3], f[4], f[5]); i += 12;
        }
        else if (g == 3 || g == 4)
        {
            int debut = g == 3 ? 6 : 7, m = (int)f[debut - 1];
            for (int k = 0; k < m; k++) { double x = f[debut + 2 * k], y = f[debut + 2 * k + 1]; if (k) CGContextAddLineToPoint(c, x, y); else CGContextMoveToPoint(c, x, y); }
            CGColorRef t = Teinte(f[2], f[1]); if (g == 4 || f[4] > 0) CGContextClosePath(c);
            if (g == 3) { CGContextSetLineWidth(c, f[3]); CGContextSetStrokeColorWithColor(c, t); CGContextStrokePath(c); } else Remplir(c, f[1], f[2], f[3], f[4], f[5]);
            CGColorRelease(t); i += debut + 2 * m;
        }
        else if (g == 5)
        {
            CGColorRef t = Teinte(f[2], f[1]); NSFont *p = [NSFont systemFontOfSize:f[5] * 0.95 weight:NSFontWeightBold];
            NSAttributedString *s = [[NSAttributedString alloc] initWithString:[Appeler(@"texte", @[]) toString] attributes:@{ (id)kCTFontAttributeName: p, (id)kCTForegroundColorAttributeName: (__bridge id)t }];
            CTLineRef l = CTLineCreateWithAttributedString((CFAttributedStringRef)s); double w = CTLineGetTypographicBounds(l, NULL, NULL, NULL);
            CGContextSaveGState(c); CGContextTranslateCTM(c, f[3] - w / 2, f[4] + p.capHeight / 2); CGContextScaleCTM(c, 1, -1); CGContextSetTextMatrix(c, CGAffineTransformIdentity); CGContextSetTextPosition(c, 0, 0); CTLineDraw(l, c); CGContextRestoreGState(c);
            CFRelease(l); CGColorRelease(t); i += 6;
        }
        else break;
    }
    CGContextRestoreGState(c);
}

/* ---------- Volume du Mac ---------- */
static double Volume(void)
{
    AudioObjectPropertyAddress a = { kAudioHardwarePropertyDefaultOutputDevice, kAudioObjectPropertyScopeGlobal, 0 }; AudioDeviceID d = 0; UInt32 n = sizeof d;
    if (AudioObjectGetPropertyData(kAudioObjectSystemObject, &a, 0, NULL, &n, &d) || !d) return -1;
    UInt32 muet = 0; a.mSelector = kAudioDevicePropertyMute; a.mScope = kAudioDevicePropertyScopeOutput; n = sizeof muet; if (AudioObjectGetPropertyData(d, &a, 0, NULL, &n, &muet)) muet = 0;
    Float32 v = 0; a.mSelector = 'vmvc'; n = sizeof v; // volume principal virtuel
    if (AudioObjectGetPropertyData(d, &a, 0, NULL, &n, &v)) return -1;
    return muet ? 0 : v;
}

/* ---------- L'animal sur le bureau ---------- */
@interface VueAnimal : NSView @end
@implementation VueAnimal
- (BOOL)isFlipped { return YES; }
- (void)drawRect:(NSRect)r { CGContextRef c = NSGraphicsContext.currentContext.CGContext; CGContextClearRect(c, self.bounds); Peindre(c); }
@end

@interface Familier : NSObject
@property (nonatomic) BOOL pause; @property (copy) void (^pauseChangee)(void); @property BOOL simule, balade; @property NSPoint simulation; @property int simuleBoutons; @property long images, tics; @property double duree, dureeDessin; @property (readonly) NSPanel *panneau;
- (void)tic;
@end
@implementation Familier { VueAnimal *vue; int clics; double molette, dernier, dessus, voix, luVolume, volume; NSPoint avant; NSMutableArray *ecoutes; }
- (instancetype)init
{
    self = [super init]; volume = -2; voix = -10; ecoutes = [NSMutableArray array];
    _panneau = [[NSPanel alloc] initWithContentRect:NSMakeRect(-5000, -5000, 10, 10) styleMask:NSWindowStyleMaskBorderless | NSWindowStyleMaskNonactivatingPanel backing:NSBackingStoreBuffered defer:NO];
    _panneau.title = @"Nebulou (animal)"; _panneau.opaque = NO; _panneau.backgroundColor = NSColor.clearColor; _panneau.hasShadow = NO; _panneau.ignoresMouseEvents = YES; _panneau.hidesOnDeactivate = NO; _panneau.releasedWhenClosed = NO; _panneau.animationBehavior = NSWindowAnimationBehaviorNone;
    _panneau.level = NSScreenSaverWindowLevel; _panneau.collectionBehavior = NSWindowCollectionBehaviorCanJoinAllSpaces | NSWindowCollectionBehaviorStationary | NSWindowCollectionBehaviorFullScreenAuxiliary | NSWindowCollectionBehaviorIgnoresCycle;
    vue = [[VueAnimal alloc] initWithFrame:NSMakeRect(0, 0, 10, 10)]; _panneau.contentView = vue; [_panneau setAccessibilityElement:NO];
    __weak Familier *moi = self; NSEventMask m = NSEventMaskLeftMouseDown | NSEventMaskRightMouseDown | NSEventMaskOtherMouseDown | NSEventMaskScrollWheel;
    id a = [NSEvent addGlobalMonitorForEventsMatchingMask:m handler:^(NSEvent *e) { [moi recevoir:e]; }]; if (a) [ecoutes addObject:a];
    a = [NSEvent addLocalMonitorForEventsMatchingMask:m handler:^NSEvent *(NSEvent *e) { [moi recevoir:e]; return e; }]; if (a) [ecoutes addObject:a];
    return self;
}
- (void)recevoir:(NSEvent *)e
{
    if (e.type == NSEventTypeScrollWheel) { if (e.momentumPhase == NSEventPhaseNone) molette += e.hasPreciseScrollingDeltas ? e.scrollingDeltaY / 40 : e.scrollingDeltaY; }
    else if (e.type == NSEventTypeLeftMouseDown) clics |= 2; else if (e.type == NSEventTypeRightMouseDown) clics |= 4; else if (e.buttonNumber == 2) clics |= 8;
}
- (void)setPause:(BOOL)p { if (_pause == p) return; _pause = p; if (p) [_panneau orderOut:nil]; if (_pauseChangee) _pauseChangee(); }
- (void)tic { double d = NSProcessInfo.processInfo.systemUptime; [self image]; _tics++; _duree += NSProcessInfo.processInfo.systemUptime - d; }
- (void)image
{
    if (_pause) { clics = 0; molette = 0; return; }
    double t = NSProcessInfo.processInfo.systemUptime, H = NSMaxY(NSScreen.screens.firstObject.frame); NSPoint p = _simule ? _simulation : NSEvent.mouseLocation;
    if (_balade) p = _simulation = NSMakePoint(500 + 300 * sin(t * 1.6), H - 400 - 150 * sin(t * 2.3)); // pour la mesure
    if (_simule) { clics |= _simuleBoutons & 14; _simuleBoutons &= 1; }
    BOOL bas = _simule ? _simuleBoutons & 1 : NSEvent.pressedMouseButtons & 1, voc = NO; double v = -1;
    if (t - luVolume > 0.15) { luVolume = t; v = Volume(); if (v >= 0 && volume >= 0 && fabs(v - volume) > 0.001 && t - voix > 0.45) { voc = YES; voix = t; } if (volume < -1 || v < 0 || voc || fabs(v - volume) <= 0.001) volume = v; }
    BOOL change = [Appeler(@"doitDessiner", @[]) toBool] || p.x != avant.x || p.y != avant.y || bas || clics || fabs(molette) > 0.05 || voc;
    if (!change && t - dernier < Etat[4]) return; // au repos, l'image change lentement
    dernier = t; avant = p; NSScreen *e = NSScreen.screens.firstObject; for (NSScreen *x in NSScreen.screens) if (NSMouseInRect(p, x.frame, NO)) e = x;
    NSRect r = e.frame; int bt = (bas ? 1 : 0) | clics | (voc ? 32 : 0); double mo = fabs(molette) > 0.05 ? MAX(-3, MIN(3, molette)) : 0; clics = 0; molette = 0;
    if (![Appeler(@"pas", @[ @(t), @(p.x), @(H - p.y), @(bt), @(mo), @(voc ? v : -1), @(NSMinX(r)), @(H - NSMaxY(r)), @(NSMaxX(r)), @(H - NSMinY(r)), @1, @(e.backingScaleFactor) ]) toInt32]) return;
    [_panneau setFrame:NSMakeRect(Etat[0], H - Etat[1] - Etat[3], Etat[2], Etat[3]) display:NO]; vue.needsDisplay = YES; double d = NSProcessInfo.processInfo.systemUptime; [vue displayIfNeeded]; _dureeDessin += NSProcessInfo.processInfo.systemUptime - d; _images++;
    if (!_panneau.visible || t - dessus > 1) { dessus = t; [_panneau orderFrontRegardless]; }
}
@end

/* ---------- Démarrage à l'ouverture de session ---------- */
static NSString *CheminAgent(void) { return [NSHomeDirectory() stringByAppendingPathComponent:@"Library/LaunchAgents/fr.nebuliris.Nebulou.plist"]; }
static BOOL DemarrageActif(void) { return [NSFileManager.defaultManager fileExistsAtPath:CheminAgent()]; }
static BOOL ReglerDemarrage(BOOL oui)
{
    NSString *c = CheminAgent();
    if (!oui) return [NSFileManager.defaultManager removeItemAtPath:c error:NULL] || !DemarrageActif();
    [NSFileManager.defaultManager createDirectoryAtPath:c.stringByDeletingLastPathComponent withIntermediateDirectories:YES attributes:nil error:NULL];
    return [@{ @"Label": @"fr.nebuliris.Nebulou", @"ProgramArguments": @[ NSBundle.mainBundle.executablePath, @"--discret" ], @"RunAtLoad": @YES } writeToFile:c atomically:YES];
}

/* Le projet s'appelait Chat Curseur : on reprend les réglages, les animaux ajoutés et le lancement automatique */
static void Reprendre(NSString *ancien, NSString *nouveau)
{
    NSFileManager *g = NSFileManager.defaultManager; if ([g fileExistsAtPath:ancien] && ![g fileExistsAtPath:nouveau]) [g moveItemAtPath:ancien toPath:nouveau error:NULL];
}
static void ReprendreDemarrage(NSString *ancien)
{
    if ([NSFileManager.defaultManager fileExistsAtPath:ancien] && ReglerDemarrage(YES)) [NSFileManager.defaultManager removeItemAtPath:ancien error:NULL];
}

/* ---------- Fenêtre de réglages ---------- */
static NSColor *Couleur(NSString *h) { unsigned k = 0; [[NSScanner scannerWithString:[h substringFromIndex:1]] scanHexInt:&k]; return [NSColor colorWithSRGBRed:((k >> 16) & 255) / 255. green:((k >> 8) & 255) / 255. blue:(k & 255) / 255. alpha:1]; }
@interface VueHaute : NSView @end
@implementation VueHaute - (BOOL)isFlipped { return YES; } @end

// Le fond de la fenêtre : le ciel du crépuscule
@interface VueCiel : VueHaute @end
@implementation VueCiel
- (void)drawRect:(NSRect)r { [[[NSGradient alloc] initWithColorsAndLocations:Couleur(@"#A99CEC"), 0.0, Couleur(@"#CDB4EE"), 0.38, Couleur(@"#F7C3CF"), 0.7, Couleur(@"#FFDCC2"), 1.0, nil] drawInRect:self.bounds angle:90]; }
@end
// Le décor de l'aperçu : ciel, lune et collines, dans un cadre arrondi
static void Decor(NSSize z)
{
    double l = z.width, h = z.height; [NSGraphicsContext saveGraphicsState]; [[NSBezierPath bezierPathWithRoundedRect:NSMakeRect(0, 0, l, h) xRadius:16 yRadius:16] addClip];
    [[[NSGradient alloc] initWithColorsAndLocations:Couleur(@"#A99CEC"), 0.0, Couleur(@"#CDB4EE"), 0.45, Couleur(@"#F7C3CF"), 0.85, Couleur(@"#F7C3CF"), 1.0, nil] drawInRect:NSMakeRect(0, 0, l, h) angle:90];
    for (int i = 0; i < 2; i++) { double r = h * (i ? 0.41 : 0.48); [[Couleur(@"#FFF3D0") colorWithAlphaComponent:i ? 1 : 0.25] setFill]; [[NSBezierPath bezierPathWithOvalInRect:NSMakeRect(l / 2 - r, h * 0.5 - r, 2 * r, 2 * r)] fill]; }
    static const double y[3][4] = { { 0.72, 0.58, 0.9, 0.66 }, { 0.84, 0.68, 0.9, 0.72 }, { 0.86, 0.76, 0.84, 0.8 } }; NSArray *k = @[ @"#C3A3E2", @"#927AD3", @"#6A57B5" ];
    for (int i = 0; i < 3; i++)
    {
        NSBezierPath *p = [NSBezierPath bezierPath]; [p moveToPoint:NSMakePoint(0, h * y[i][0])]; [p curveToPoint:NSMakePoint(l, h * y[i][3]) controlPoint1:NSMakePoint(l * 0.3, h * y[i][1]) controlPoint2:NSMakePoint(l * 0.6, h * y[i][2])];
        [p lineToPoint:NSMakePoint(l, h)]; [p lineToPoint:NSMakePoint(0, h)]; [p closePath]; [Couleur(k[i]) setFill]; [p fill];
    }
    [NSGraphicsContext restoreGraphicsState];
}

@interface VueScene : NSView @end
@implementation VueScene { double t; }
- (BOOL)isFlipped { return YES; }
- (void)drawRect:(NSRect)r
{
    Decor(self.bounds.size);
    double m = NSProcessInfo.processInfo.systemUptime, dt = MAX(0.001, MIN(0.1, m - t)); t = m; NSPoint p = [self convertPoint:self.window.mouseLocationOutsideOfEventStream fromView:nil];
    [Appeler(@"apercu", @[ @(dt), @(NSWidth(self.bounds)), @(NSHeight(self.bounds)), @(p.x), @(p.y), @((BOOL)NSPointInRect(p, self.bounds)) ]) toInt32]; Peindre(NSGraphicsContext.currentContext.CGContext);
}
@end

// Une vignette d'animal, ou une pastille de couleur
@interface Tuile : NSButton @property (copy) NSString *animal, *teinte, *cle; @property BOOL choisie; @end
@implementation Tuile
- (BOOL)isFlipped { return YES; }
- (void)drawRect:(NSRect)r
{
    NSRect b = NSInsetRect(self.bounds, 1.5, 1.5); NSBezierPath *f = [NSBezierPath bezierPathWithRoundedRect:b xRadius:10 yRadius:10];
    if (self.highlighted) { [Couleur(@"#EBE1FA") setFill]; [f fill]; }
    if (_choisie) { [Couleur(@"#FFF6EC") setFill]; [f fill]; [Couleur(@"#2C1F4A") setStroke]; f.lineWidth = 2; [f stroke]; }
    if (_animal) { [Appeler(@"vignette", @[ _animal, @(NSWidth(self.bounds)), @(NSHeight(self.bounds)) ]) toInt32]; Peindre(NSGraphicsContext.currentContext.CGContext); }
    else if (_teinte.length) { NSBezierPath *o = [NSBezierPath bezierPathWithOvalInRect:NSInsetRect(self.bounds, 5, 5)]; [Couleur(_teinte) setFill]; [o fill]; [[NSColor colorWithWhite:0 alpha:0.2] setStroke]; [o stroke]; }
    else { NSDictionary *a = @{ NSFontAttributeName: [NSFont systemFontOfSize:12], NSForegroundColorAttributeName: Couleur(@"#2C1F4A") }; NSSize s = [self.title sizeWithAttributes:a]; [self.title drawAtPoint:NSMakePoint((NSWidth(self.bounds) - s.width) / 2, (NSHeight(self.bounds) - s.height) / 2) withAttributes:a]; }
}
- (void)drawFocusRingMask { [[NSBezierPath bezierPathWithRoundedRect:self.bounds xRadius:10 yRadius:10] fill]; }
- (NSRect)focusRingMaskBounds { return self.bounds; }
@end

@class App;
@interface FenetreDepot : NSWindow @property (weak) App *app; @end

@interface App : NSObject <NSApplicationDelegate, NSWindowDelegate>
- (instancetype)initAvecDossier:(NSString *)d;
@property Familier *animal; @property FenetreDepot *fenetre;
- (void)ajouter:(NSArray<NSURL *> *)fichiers;
- (void)ouvrir;
@end
@implementation FenetreDepot
- (NSDragOperation)draggingEntered:(id<NSDraggingInfo>)i { return [i.draggingPasteboard canReadObjectForClasses:@[ NSURL.class ] options:@{ NSPasteboardURLReadingFileURLsOnlyKey: @YES }] ? NSDragOperationCopy : NSDragOperationNone; }
- (BOOL)performDragOperation:(id<NSDraggingInfo>)i { [self.app ajouter:[i.draggingPasteboard readObjectsForClasses:@[ NSURL.class ] options:@{ NSPasteboardURLReadingFileURLsOnlyKey: @YES }]]; return YES; }
@end

static App *Moi;
static OSStatus Raccourci(EventHandlerCallRef s, EventRef e, void *x) { Moi.animal.pause = !Moi.animal.pause; return noErr; }

@implementation App
{
    NSStatusItem *icone; NSMenuItem *pauseMenu; dispatch_source_t horloge; NSTimer *image; id<NSObject> activite; NSString *dossier, *premiereErreur; NSTimer *sauvegarde, *finMessage;
    NSView *bandeau; NSTextField *nom, *etat, *message; NSSwitch *marche; NSButton *retirer; VueScene *scene; NSView *gauche, *grille; NSScrollView *droite, *defileGrille; NSMutableDictionary *mesures; NSString *cleCouleur;
}
- (instancetype)initAvecDossier:(NSString *)d { self = [super init]; dossier = d; return self; }

/* Fichiers */
- (NSString *)animaux { return [dossier stringByAppendingPathComponent:@"animaux"]; }
- (void)enregistrer
{
    [sauvegarde invalidate]; sauvegarde = nil; [NSFileManager.defaultManager createDirectoryAtPath:dossier withIntermediateDirectories:YES attributes:nil error:NULL];
    [[Appeler(@"reglages", @[]) toString] writeToFile:[dossier stringByAppendingPathComponent:@"reglages.txt"] atomically:YES encoding:NSUTF8StringEncoding error:NULL];
}
- (void)enregistrerBientot { [sauvegarde invalidate]; sauvegarde = [NSTimer scheduledTimerWithTimeInterval:0.4 target:self selector:@selector(enregistrer) userInfo:nil repeats:NO]; }
// Renvoie l'id de l'animal, ou nil et une explication
- (NSString *)lire:(NSString *)chemin copier:(BOOL)copier message:(NSString **)m
{
    NSDictionary *a = [NSFileManager.defaultManager attributesOfItemAtPath:chemin.stringByResolvingSymlinksInPath error:NULL];
    if (!a) { *m = @"Le fichier est introuvable."; return nil; }
    if (![a.fileType isEqual:NSFileTypeRegular]) { *m = @"Déposez un fichier .animal, pas un dossier."; return nil; }
    if (a.fileSize > MaxFichier) { *m = @"Le fichier est trop gros pour un fichier d'animal (256 Ko au maximum)."; return nil; }
    NSData *d = [NSData dataWithContentsOfFile:chemin]; if (!d) { *m = @"Le fichier est illisible."; return nil; }
    NSString *t = [[NSString alloc] initWithData:d encoding:NSUTF8StringEncoding]; if (!t) { *m = @"Ce n'est pas un fichier d'animal : son contenu n'est pas du texte."; return nil; }
    NSDictionary *r = [NSJSONSerialization JSONObjectWithData:[[Appeler(@"ajouter", @[ t ]) toString] dataUsingEncoding:NSUTF8StringEncoding] options:0 error:NULL];
    if (r[@"erreur"] || !r[@"id"]) { *m = r[@"erreur"] ?: @"Le fichier est abîmé ou incomplet."; return nil; }
    *m = [r[@"nom"] stringByAppendingString:@" a rejoint vos animaux."];
    if (copier)
    {
        [NSFileManager.defaultManager createDirectoryAtPath:self.animaux withIntermediateDirectories:YES attributes:nil error:NULL];
        if (![d writeToFile:[self.animaux stringByAppendingPathComponent:[r[@"id"] stringByAppendingString:@".animal"]] atomically:YES]) *m = @"L'animal est là, mais il n'a pas pu être enregistré pour la prochaine fois.";
    }
    return r[@"id"];
}
- (void)charger
{
    for (NSString *f in [NSFileManager.defaultManager contentsOfDirectoryAtPath:self.animaux error:NULL]) if ([f hasSuffix:@".animal"])
    {
        NSString *m; if (![self lire:[self.animaux stringByAppendingPathComponent:f] copier:NO message:&m] && !premiereErreur) premiereErreur = [NSString stringWithFormat:@"Un animal ajouté n'a pas pu être chargé. %@ : %@", f, m];
    }
    NSString *t = [NSString stringWithContentsOfFile:[dossier stringByAppendingPathComponent:@"reglages.txt"] encoding:NSUTF8StringEncoding error:NULL]; if (t) Appeler(@"lire", @[ t ]);
}

/* Lancement */
- (void)applicationDidFinishLaunching:(NSNotification *)n
{
    NSString *id_ = NSBundle.mainBundle.bundleIdentifier;
    if (id_) for (NSRunningApplication *a in [NSRunningApplication runningApplicationsWithBundleIdentifier:id_])
        if (a.processIdentifier != getpid()) { [NSDistributedNotificationCenter.defaultCenter postNotificationName:@"fr.nebuliris.Nebulou.ouvrir" object:nil userInfo:nil deliverImmediately:YES]; [NSApp terminate:nil]; return; } // déjà lancé : on ouvre sa fenêtre
    [NSDistributedNotificationCenter.defaultCenter addObserver:self selector:@selector(ouvrir) name:@"fr.nebuliris.Nebulou.ouvrir" object:nil suspensionBehavior:NSNotificationSuspensionBehaviorDeliverImmediately];
    [self charger]; if (DemarrageActif()) ReglerDemarrage(YES); // suit l'application si on l'a déplacée
    activite = [NSProcessInfo.processInfo beginActivityWithOptions:NSActivityUserInitiatedAllowingIdleSystemSleep | NSActivityLatencyCritical reason:@"Animer l'animal"];
    self.animal = [Familier new]; __weak App *moi = self; self.animal.pauseChangee = ^{ [moi etatChange]; };
    Familier *f = self.animal; horloge = dispatch_source_create(DISPATCH_SOURCE_TYPE_TIMER, 0, DISPATCH_TIMER_STRICT, dispatch_get_main_queue()); // stricte : macOS ne la retarde pas
    dispatch_source_set_timer(horloge, DISPATCH_TIME_NOW, NSEC_PER_SEC / 60, 0); dispatch_source_set_event_handler(horloge, ^{ [f tic]; }); dispatch_resume(horloge);

    EventTypeSpec type = { kEventClassKeyboard, kEventHotKeyPressed }; InstallApplicationEventHandler(&Raccourci, 1, &type, NULL, NULL); EventHotKeyRef cle; EventHotKeyID num = { 'chat', 1 };
    RegisterEventHotKey(kVK_ANSI_C, controlKey | optionKey, num, GetApplicationEventTarget(), 0, &cle);

    icone = [NSStatusBar.systemStatusBar statusItemWithLength:NSSquareStatusItemLength]; icone.button.image = [self patte]; icone.button.accessibilityLabel = @"Nébulou"; NSMenu *m = [NSMenu new];
    [m addItemWithTitle:@"Ouvrir Nébulou" action:@selector(ouvrir) keyEquivalent:@""].target = self; pauseMenu = [m addItemWithTitle:@"Mettre en pause" action:@selector(basculer) keyEquivalent:@""]; pauseMenu.target = self; [m addItem:NSMenuItem.separatorItem];
    [m addItemWithTitle:@"Quitter" action:@selector(terminate:) keyEquivalent:@"q"]; icone.menu = m;
    // Menu de l'application : raccourcis habituels pendant que la fenêtre est ouverte
    NSMenu *barre = [NSMenu new], *a = [NSMenu new]; [a addItemWithTitle:@"Fermer la fenêtre" action:@selector(performClose:) keyEquivalent:@"w"]; [a addItemWithTitle:@"Quitter Nébulou" action:@selector(terminate:) keyEquivalent:@"q"]; [barre addItemWithTitle:@"" action:nil keyEquivalent:@""].submenu = a; NSApp.mainMenu = barre;
    if (![NSProcessInfo.processInfo.arguments containsObject:@"--discret"]) [self ouvrir];
}
- (NSImage *)patte
{
    NSImage *i = [NSImage imageWithSize:NSMakeSize(18, 18) flipped:NO drawingHandler:^BOOL(NSRect r) {
        [NSColor.blackColor setFill]; [[NSBezierPath bezierPathWithOvalInRect:NSMakeRect(4.5, 2, 9, 7.5)] fill];
        double q[4][2] = { { 1.2, 8 }, { 4.9, 11.6 }, { 9.5, 11.6 }, { 13.2, 8 } }; for (int k = 0; k < 4; k++) [[NSBezierPath bezierPathWithOvalInRect:NSMakeRect(q[k][0], q[k][1], 3.6, 4.4)] fill];
        return YES; }];
    i.template = YES; return i;
}
- (void)basculer { self.animal.pause = !self.animal.pause; }
- (BOOL)applicationShouldHandleReopen:(NSApplication *)a hasVisibleWindows:(BOOL)v { [self ouvrir]; return NO; }
- (void)application:(NSApplication *)a openURLs:(NSArray<NSURL *> *)u { dispatch_async(dispatch_get_main_queue(), ^{ [self ouvrir]; [self ajouter:u]; }); }
- (void)applicationWillTerminate:(NSNotification *)n { if (self.animal) [self enregistrer]; }
- (BOOL)applicationSupportsSecureRestorableState:(NSApplication *)a { return YES; }

/* Fenêtre */
- (NSTextField *)texte:(NSString *)t taille:(double)s gras:(BOOL)g gris:(BOOL)gris
{
    NSTextField *l = [NSTextField wrappingLabelWithString:t]; l.selectable = NO; l.font = (g ? [NSFont fontWithName:@"BagelFatOne-Regular" size:s + 2] : nil) ?: [NSFont systemFontOfSize:s weight:g ? NSFontWeightBold : NSFontWeightRegular]; l.textColor = Couleur(gris ? @"#5D4E80" : @"#2C1F4A"); return l;
}
- (NSButton *)bouton:(NSString *)t action:(SEL)a { NSButton *b = [NSButton buttonWithTitle:t target:self action:a]; return b; }
- (void)ouvrir
{
    if (!self.animal) return;
    if (!self.fenetre)
    {
        FenetreDepot *f = [[FenetreDepot alloc] initWithContentRect:NSMakeRect(0, 0, 860, 620) styleMask:NSWindowStyleMaskTitled | NSWindowStyleMaskClosable | NSWindowStyleMaskMiniaturizable | NSWindowStyleMaskResizable backing:NSBackingStoreBuffered defer:NO];
        f.app = self; f.title = @"Nébulou"; f.releasedWhenClosed = NO; f.delegate = self; f.contentMinSize = NSMakeSize(760, 480); f.titlebarAppearsTransparent = YES; f.backgroundColor = Couleur(@"#A99CEC"); f.appearance = [NSAppearance appearanceNamed:NSAppearanceNameAqua]; [f registerForDraggedTypes:@[ NSPasteboardTypeFileURL ]]; self.fenetre = f;
        NSView *c = [VueCiel new]; f.contentView = c;
        gauche = [VueHaute new]; [c addSubview:gauche]; nom = [self texte:@"" taille:20 gras:YES gris:NO]; [gauche addSubview:nom]; etat = [self texte:@"" taille:13 gras:NO gris:NO]; etat.alignment = NSTextAlignmentRight; [gauche addSubview:etat];
        marche = [NSSwitch new]; marche.target = self; marche.action = @selector(changeMarche); marche.accessibilityLabel = @"Animal en marche"; [gauche addSubview:marche]; scene = [VueScene new]; [gauche addSubview:scene];
        defileGrille = [NSScrollView new]; defileGrille.drawsBackground = NO; defileGrille.hasVerticalScroller = YES; defileGrille.autohidesScrollers = YES; grille = [VueHaute new]; defileGrille.documentView = grille; [gauche addSubview:defileGrille];
        int i = 0; for (NSArray *e in Contenu()[@"essais"]) { NSButton *b = [self bouton:e[1] action:@selector(essayer:)]; b.identifier = e[0]; b.tag = 100 + i++; b.controlSize = NSControlSizeSmall; b.font = [NSFont systemFontOfSize:11]; [gauche addSubview:b]; }
        NSButton *a = [self bouton:@"Ajouter un animal…" action:@selector(choisirFichier)]; a.tag = 200; [gauche addSubview:a]; retirer = [self bouton:@"Retirer" action:@selector(retirerAnimal)]; [gauche addSubview:retirer];
        droite = [NSScrollView new]; droite.hasVerticalScroller = YES; droite.autohidesScrollers = YES; droite.drawsBackground = YES; droite.backgroundColor = Couleur(@"#FFF6EC"); droite.wantsLayer = YES; droite.layer.cornerRadius = 16; droite.layer.masksToBounds = YES; droite.documentView = [VueHaute new]; [c addSubview:droite];
        bandeau = [VueHaute new]; bandeau.wantsLayer = YES; bandeau.layer.backgroundColor = Couleur(@"#2C1F4A").CGColor; bandeau.hidden = YES; [c addSubview:bandeau]; message = [self texte:@"" taille:13 gras:NO gris:NO]; message.textColor = NSColor.whiteColor; [bandeau addSubview:message];
        [self remplir]; [self placer]; [self etatChange]; [f center];
        image = [NSTimer timerWithTimeInterval:1 / 60. repeats:YES block:^(NSTimer *t) { if (self.fenetre.occlusionState & NSWindowOcclusionStateVisible) self->scene.needsDisplay = YES; }]; [NSRunLoop.mainRunLoop addTimer:image forMode:NSRunLoopCommonModes];
    }
    [NSApp setActivationPolicy:NSApplicationActivationPolicyRegular]; [self.fenetre makeKeyAndOrderFront:nil]; [NSApp activateIgnoringOtherApps:YES];
    if (premiereErreur) { [self dire:premiereErreur]; premiereErreur = nil; }
}
// Fermée, la fenêtre laisse l'animal seul : l'application quitte alors le Dock
- (void)windowWillClose:(NSNotification *)n
{
    [image invalidate]; image = nil; [NSColorPanel.sharedColorPanel orderOut:nil]; [self enregistrer]; [NSApp setActivationPolicy:NSApplicationActivationPolicyAccessory]; dispatch_async(dispatch_get_main_queue(), ^{ self.fenetre = nil; });
}
- (void)windowDidResize:(NSNotification *)n { [self placer]; }
- (void)placer
{
    NSRect c = self.fenetre.contentView.bounds; double w = NSWidth(c), h = NSHeight(c), D = 350, g = w - D - 42, sc = MIN(260, h * 0.4);
    gauche.frame = NSMakeRect(14, 14, g, h - 28); droite.frame = NSMakeRect(w - D - 14, 14, D, h - 28);
    nom.frame = NSMakeRect(0, 0, g - 160, 28); [marche sizeToFit]; double lm = NSWidth(marche.frame); marche.frame = NSMakeRect(g - lm, 2, lm, NSHeight(marche.frame)); etat.frame = NSMakeRect(g - lm - 90, 5, 82, 20);
    scene.frame = NSMakeRect(0, 38, g, sc); double y = 38 + sc + 8, le = (g + 6) / 6;
    for (int i = 0; i < 6; i++) [gauche viewWithTag:100 + i].frame = NSMakeRect(i * le - 3, y, le, 24);
    y += 32; double bas = h - 28 - 32; defileGrille.frame = NSMakeRect(0, y, g, MAX(40, bas - y - 6)); NSButton *a = [gauche viewWithTag:200]; [a sizeToFit]; a.frame = NSMakeRect(-4, bas, NSWidth(a.frame), 30); [retirer sizeToFit]; retirer.frame = NSMakeRect(NSMaxX(a.frame), bas, NSWidth(retirer.frame), 30);
    double lt = g / 6; int k = 0; for (NSView *v in grille.subviews) { v.frame = NSMakeRect((k % 6) * lt + 2, (k / 6) * 64, lt - 4, 60); k++; }
    grille.frame = NSMakeRect(0, 0, g, MAX(((k + 5) / 6) * 64, 10));
    double hm = [message sizeThatFits:NSMakeSize(w - 32, 200)].height + 2; bandeau.frame = NSMakeRect(0, h - hm - 20, w, hm + 20); message.frame = NSMakeRect(16, 10, w - 32, hm);
}
- (void)remplir
{
    NSDictionary *o = Contenu(); nom.stringValue = o[@"nom"]; retirer.hidden = ![o[@"ajoute"] boolValue]; for (NSView *v in grille.subviews.copy) [v removeFromSuperview];
    for (NSDictionary *a in o[@"animaux"]) { Tuile *t = [Tuile new]; t.title = a[@"nom"]; t.bordered = NO; t.animal = a[@"id"]; t.choisie = [a[@"id"] isEqual:o[@"animal"]]; t.toolTip = a[@"nom"]; t.accessibilityLabel = a[@"nom"]; t.target = self; t.action = @selector(choisir:); [grille addSubview:t]; }
    NSPoint pos = droite.documentVisibleRect.origin; NSView *p = [VueHaute new]; double L = 350, m = 16, y = 12; mesures = [NSMutableDictionary dictionary];
    for (NSDictionary *r in o[@"reglages"])
    {
        NSString *type = r[@"type"], *cle = r[@"cle"], *tx = r[@"texte"];
        if ([type isEqual:@"titre"] || [type isEqual:@"note"])
        {
            BOOL titre = [type isEqual:@"titre"]; NSTextField *l = [self texte:tx taille:titre ? 16 : 12 gras:titre gris:!titre]; double h = [l sizeThatFits:NSMakeSize(L - 2 * m, 400)].height; if (titre) y += 6; l.frame = NSMakeRect(m, y, L - 2 * m, h + 2); [p addSubview:l]; y += h + 10;
        }
        else if ([type isEqual:@"bascule"] || [type isEqual:@"demarrage"])
        {
            NSTextField *l = [self texte:tx taille:13 gras:NO gris:NO]; l.frame = NSMakeRect(m, y + 3, L - 2 * m - 50, 18); [p addSubview:l]; NSSwitch *s = [NSSwitch new]; s.controlSize = NSControlSizeSmall; [s sizeToFit]; s.frame = NSMakeRect(L - m - NSWidth(s.frame), y, NSWidth(s.frame), NSHeight(s.frame));
            BOOL v = cle ? [r[@"valeur"] boolValue] : DemarrageActif(); s.state = v ? NSControlStateValueOn : NSControlStateValueOff; s.identifier = cle; s.accessibilityLabel = tx; s.target = self; s.action = cle ? @selector(changeBascule:) : @selector(changeDemarrage:); [p addSubview:s]; y += 30;
        }
        else if ([type isEqual:@"curseur"])
        {
            NSTextField *l = [self texte:tx taille:13 gras:NO gris:NO], *v = [self texte:[Appeler(@"mesure", @[ cle, r[@"valeur"] ]) toString] taille:12 gras:NO gris:YES]; v.alignment = NSTextAlignmentRight; l.frame = NSMakeRect(m, y, 220, 18); v.frame = NSMakeRect(L - m - 90, y, 90, 18); [p addSubview:l]; [p addSubview:v]; mesures[cle] = v;
            NSSlider *s = [NSSlider sliderWithValue:[r[@"valeur"] doubleValue] minValue:[r[@"min"] doubleValue] maxValue:[r[@"max"] doubleValue] target:self action:@selector(changeCurseur:)]; s.identifier = cle; s.accessibilityLabel = tx; s.frame = NSMakeRect(m, y + 20, L - 2 * m, 24); [p addSubview:s]; y += 52;
        }
        else if ([type isEqual:@"couleur"])
        {
            NSTextField *l = [self texte:tx taille:13 gras:NO gris:NO]; l.frame = NSMakeRect(m, y, L - 2 * m, 18); [p addSubview:l]; y += 20; double x = m - 4; NSString *v = r[@"valeur"]; NSMutableArray *c = [r[@"palette"] mutableCopy];
            if (v.length && ![c containsObject:v]) [c addObject:v]; if ([r[@"naturel"] boolValue]) [c insertObject:@"" atIndex:0]; [c addObject:@"autre"];
            for (NSString *k in c)
            {
                BOOL autre = [k isEqual:@"autre"]; Tuile *t = [Tuile new]; t.bordered = NO; t.cle = cle; t.title = autre ? @"Autre…" : k.length ? @"" : @"Naturel"; t.teinte = autre ? nil : k; t.choisie = !autre && [k isEqual:v]; t.accessibilityLabel = [NSString stringWithFormat:@"%@ %@", tx, k.length ? k : @"Naturel"]; t.target = self; t.action = autre ? @selector(autreCouleur:) : @selector(prendCouleur:);
                if (autre) t.identifier = v; double lt = autre || !k.length ? 56 : 30; if (x + lt > L - m + 4) { x = m - 4; y += 32; } t.frame = NSMakeRect(x, y, lt, 30); [p addSubview:t]; x += lt;
            }
            y += 40;
        }
    }
    NSButton *q = [NSButton buttonWithTitle:@"Quitter Nébulou" target:NSApp action:@selector(terminate:)]; [q sizeToFit]; q.frame = NSMakeRect(m - 5, y, NSWidth(q.frame), 30); [p addSubview:q]; y += 44;
    p.frame = NSMakeRect(0, 0, L, y); droite.documentView = p; [p scrollPoint:pos]; [self placer]; [self.fenetre recalculateKeyViewLoop];
}
- (void)etatChange
{
    BOOL p = self.animal.pause; pauseMenu.title = p ? @"Reprendre" : @"Mettre en pause"; marche.state = p ? NSControlStateValueOff : NSControlStateValueOn; etat.stringValue = p ? @"À l'arrêt" : @"En marche";
}
- (void)dire:(NSString *)t
{
    if (!self.fenetre) return;
    message.stringValue = t; bandeau.hidden = NO; [self placer]; NSAccessibilityPostNotificationWithUserInfo(NSApp, NSAccessibilityAnnouncementRequestedNotification, @{ NSAccessibilityAnnouncementKey: t });
    [finMessage invalidate]; finMessage = [NSTimer scheduledTimerWithTimeInterval:3 + t.length * 0.06 repeats:NO block:^(NSTimer *x) { self->bandeau.hidden = YES; }];
}
- (void)regler:(NSString *)cle valeur:(NSString *)v { Appeler(@"regler", @[ cle, v ]); [self enregistrerBientot]; for (NSView *x in grille.subviews) x.needsDisplay = YES; }
- (void)remplirBientot { dispatch_async(dispatch_get_main_queue(), ^{ if (self.fenetre) [self remplir]; }); } // après la fin du clic en cours
- (void)changeMarche { self.animal.pause = marche.state != NSControlStateValueOn; }
- (void)changeBascule:(NSSwitch *)s { [self regler:s.identifier valeur:s.state == NSControlStateValueOn ? @"True" : @"False"]; }
- (void)changeDemarrage:(NSSwitch *)s { BOOL v = s.state == NSControlStateValueOn; if (!ReglerDemarrage(v)) { s.state = v ? NSControlStateValueOff : NSControlStateValueOn; [self dire:@"macOS refuse ce réglage."]; } }
- (void)changeCurseur:(NSSlider *)s { double v = round(s.doubleValue * 100) / 100; [self regler:s.identifier valeur:[NSString stringWithFormat:@"%.2f", v]]; [mesures[s.identifier] setStringValue:[Appeler(@"mesure", @[ s.identifier, @(v) ]) toString]]; }
- (void)prendCouleur:(Tuile *)t { [self regler:t.cle valeur:t.teinte]; [self remplirBientot]; }
- (void)autreCouleur:(Tuile *)t
{
    cleCouleur = t.cle; NSColorPanel *p = NSColorPanel.sharedColorPanel; p.target = nil; p.showsAlpha = NO; p.continuous = YES; if (t.identifier.length) p.color = Couleur(t.identifier); p.target = self; p.action = @selector(couleurChoisie:); [p makeKeyAndOrderFront:nil];
}
- (void)couleurChoisie:(NSColorPanel *)p
{
    NSColor *c = [p.color colorUsingColorSpace:NSColorSpace.sRGBColorSpace]; if (!c || !cleCouleur) return;
    [self regler:cleCouleur valeur:[NSString stringWithFormat:@"#%02X%02X%02X", (int)lround(MAX(0, MIN(1, c.redComponent)) * 255), (int)lround(MAX(0, MIN(1, c.greenComponent)) * 255), (int)lround(MAX(0, MIN(1, c.blueComponent)) * 255)]]; [self remplirBientot];
}
- (void)choisir:(Tuile *)t { Appeler(@"choisir", @[ t.animal ]); [self enregistrerBientot]; [self remplirBientot]; }
- (void)essayer:(NSButton *)b { Appeler(@"essayer", @[ b.identifier ]); }
- (void)choisirFichier
{
    NSOpenPanel *p = [NSOpenPanel openPanel]; p.message = @"Choisissez un fichier .animal"; p.allowsMultipleSelection = YES; UTType *t = [UTType typeWithFilenameExtension:@"animal"]; if (t) p.allowedContentTypes = @[ t ];
    [p beginSheetModalForWindow:self.fenetre completionHandler:^(NSModalResponse r) { if (r == NSModalResponseOK) [self ajouter:p.URLs]; }];
}
- (void)ajouter:(NSArray<NSURL *> *)fichiers
{
    NSString *dernier, *texte, *erreur; for (NSURL *u in fichiers) { NSString *m, *i = u.isFileURL ? [self lire:u.path copier:YES message:&m] : nil; if (i) { dernier = i; texte = m; } else if (m) erreur = [NSString stringWithFormat:@"%@ : %@", u.lastPathComponent, m]; }
    if (dernier) { Appeler(@"choisir", @[ dernier ]); [self enregistrerBientot]; [self remplir]; Appeler(@"essayer", @[ @"bond" ]); }
    if (erreur ?: texte) [self dire:erreur ?: texte];
}
- (void)retirerAnimal
{
    NSDictionary *o = Contenu(); if (![Appeler(@"retirer", @[ o[@"animal"] ]) toBool]) return;
    [NSFileManager.defaultManager removeItemAtPath:[self.animaux stringByAppendingPathComponent:[o[@"animal"] stringByAppendingString:@".animal"]] error:NULL]; [self enregistrerBientot]; [self remplirBientot]; [self dire:[o[@"nom"] stringByAppendingString:@" a été retiré."]];
}
@end

/* ---------- Contrôles, sans interaction ---------- */
static BOOL EcrirePNG(CGImageRef i, NSString *f) { NSBitmapImageRep *r = [[NSBitmapImageRep alloc] initWithCGImage:i]; return [[r representationUsingType:NSBitmapImageFileTypePNG properties:@{}] writeToFile:f atomically:YES]; }
static int Planche(NSString *f)
{
    NSArray *an = @[ @"assis", @"marche", @"course", @"patte-droite", @"accroche", @"boule", @"etourdi", @"ronron", @"dort", @"miaule" ], *l = Contenu()[@"animaux"]; int W = 1300, H = 1760;
    CGColorSpaceRef e = CGColorSpaceCreateWithName(kCGColorSpaceSRGB); CGContextRef c = CGBitmapContextCreate(NULL, W, H, 8, 0, e, (CGBitmapInfo)kCGImageAlphaPremultipliedLast); CGContextTranslateCTM(c, 0, H); CGContextScaleCTM(c, 1, -1); CGContextSetRGBFillColor(c, 0.94, 0.93, 0.92, 1); CGContextFillRect(c, CGRectMake(0, 0, W, H));
    if (l.count != 16) return 1;
    for (int i = 0; i < 16; i++) for (int k = 0; k < 10; k++) { if ([Appeler(@"figer", @[ l[i][@"id"], an[k], @0.35, @(k % 2 ? 135 : 45), @(k * 130 + 65), @(i * 110 + 92), @0.72 ]) toInt32] < 50) return 1; Peindre(c); }
    CGImageRef i = CGBitmapContextCreateImage(c); BOOL ok = EcrirePNG(i, f); CGImageRelease(i); CGContextRelease(c); CGColorSpaceRelease(e); return !ok;
}
static double CPU(void) { struct rusage u; getrusage(RUSAGE_SELF, &u); return u.ru_utime.tv_sec + u.ru_stime.tv_sec + (u.ru_utime.tv_usec + u.ru_stime.tv_usec) / 1e6; }
static void Attendre(double s) { NSDate *f = [NSDate dateWithTimeIntervalSinceNow:s]; while (f.timeIntervalSinceNow > 0) @autoreleasepool { NSEvent *e = [NSApp nextEventMatchingMask:NSEventMaskAny untilDate:[NSDate dateWithTimeIntervalSinceNow:MAX(0, f.timeIntervalSinceNow)] inMode:NSDefaultRunLoopMode dequeue:YES]; if (e) [NSApp sendEvent:e]; } }
static BOOL Photo(NSView *v, NSString *f)
{
    NSBitmapImageRep *r = [v bitmapImageRepForCachingDisplayInRect:v.bounds]; [v cacheDisplayInRect:v.bounds toBitmapImageRep:r]; return [[r representationUsingType:NSBitmapImageFileTypePNG properties:@{}] writeToFile:f atomically:YES];
}
static int Echecs; static void Verifier(BOOL ok, NSString *q) { printf("%s  %s\n", ok ? "OK    " : "ECHEC ", q.UTF8String); if (!ok) Echecs++; fflush(stdout); }
static NSView *Chercher(NSView *v, BOOL (^f)(NSView *)) { if (f(v)) return v; for (NSView *x in v.subviews) { NSView *r = Chercher(x, f); if (r) return r; } return nil; }
static int Essai(App *a, NSString *sortie, NSString *dossier)
{
    [a applicationDidFinishLaunching:[NSNotification notificationWithName:@"essai" object:nil]]; Familier *f = a.animal; double H = NSMaxY(NSScreen.screens.firstObject.frame); f.simule = YES; f.simulation = NSMakePoint(600, H - 300); Attendre(1.5);
    Verifier(fabs(NSMidX(f.panneau.frame) - 600) < 60 && f.panneau.visible, @"l'animal est près de la souris"); Verifier(f.panneau.ignoresMouseEvents, @"les clics le traversent");
    f.simulation = NSMakePoint(250, H - 500); Attendre(0.25); Photo(f.panneau.contentView, [sortie stringByAppendingPathComponent:@"course.png"]); Attendre(1.5); Verifier(fabs(NSMidX(f.panneau.frame) - 250) < 60, @"il suit la souris");
    f.simuleBoutons = 2; Attendre(0.12); Photo(f.panneau.contentView, [sortie stringByAppendingPathComponent:@"clic.png"]); Verifier([[B[@"jeu"][@"acteur"][@"dessus"] toString] isEqual:@"patte-gauche"], @"il réagit au clic");
    f.pause = YES; Verifier(!f.panneau.visible, @"la pause le cache"); f.pause = NO; Attendre(0.2); Verifier(f.panneau.visible, @"il revient");
    [a ouvrir]; Attendre(1); Verifier(a.fenetre.visible, @"la fenêtre s'ouvre"); Photo(a.fenetre.contentView, [sortie stringByAppendingPathComponent:@"fenetre.png"]);
    Tuile *t = (Tuile *)Chercher(a.fenetre.contentView, ^BOOL(NSView *v) { return [v isKindOfClass:Tuile.class] && [((Tuile *)v).animal isEqual:@"panda"]; }); [t performClick:nil]; Attendre(0.8);
    NSString *r = [NSString stringWithContentsOfFile:[dossier stringByAppendingPathComponent:@"reglages.txt"] encoding:NSUTF8StringEncoding error:NULL]; Verifier([r containsString:@"Animal=panda\n"], @"un clic choisit un autre animal et l'enregistre");
    NSSwitch *s = (NSSwitch *)Chercher(a.fenetre.contentView, ^BOOL(NSView *v) { return [v isKindOfClass:NSSwitch.class] && [v.identifier isEqual:@"Patte"]; }); [s performClick:nil]; Attendre(0.6); Verifier([[B invokeMethod:@"reglages" withArguments:@[]].toString containsString:@"Patte=False"], @"un interrupteur change le réglage");
    NSString *g = [[NSBundle.mainBundle.bundlePath.stringByDeletingLastPathComponent stringByAppendingPathComponent:@"goupil.animal"] copy]; if ([NSFileManager.defaultManager fileExistsAtPath:g]) { [a ajouter:@[ [NSURL fileURLWithPath:g] ]]; Attendre(0.5); Verifier([NSFileManager.defaultManager fileExistsAtPath:[dossier stringByAppendingPathComponent:@"animaux/goupil.animal"]], @"un animal déposé est gardé"); }
    [a ajouter:@[ [NSURL fileURLWithPath:NSBundle.mainBundle.executablePath] ]]; Attendre(0.3); Photo(a.fenetre.contentView, [sortie stringByAppendingPathComponent:@"ajout.png"]);
    NSView *p = ((NSScrollView *)Chercher(a.fenetre.contentView, ^BOOL(NSView *v) { return [v isKindOfClass:NSScrollView.class] && ((NSScrollView *)v).drawsBackground; })).documentView; Photo(p, [sortie stringByAppendingPathComponent:@"reglages.png"]);
    BOOL d = ReglerDemarrage(YES) && DemarrageActif(); Verifier(d && ReglerDemarrage(NO) && !DemarrageActif(), @"le démarrage automatique s'active et se retire");
    [NSTask launchedTaskWithLaunchPath:@"/usr/sbin/screencapture" arguments:@[ @"-x", [sortie stringByAppendingPathComponent:@"ecran.png"] ]]; Attendre(2);
    NSFileManager *fm = NSFileManager.defaultManager; NSString *v1 = [dossier stringByAppendingString:@"-ancien"], *v2 = [dossier stringByAppendingString:@"-nouveau"]; [fm createDirectoryAtPath:v1 withIntermediateDirectories:YES attributes:nil error:NULL];
    [@"Animal=ours" writeToFile:[v1 stringByAppendingPathComponent:@"reglages.txt"] atomically:YES encoding:NSUTF8StringEncoding error:NULL]; Reprendre(v1, v2);
    Verifier([fm fileExistsAtPath:[v2 stringByAppendingPathComponent:@"reglages.txt"]] && ![fm fileExistsAtPath:v1], @"les réglages de Chat Curseur sont repris");
    NSString *va = [v2 stringByAppendingPathComponent:@"ancien.plist"]; [@"x" writeToFile:va atomically:YES encoding:NSUTF8StringEncoding error:NULL]; ReprendreDemarrage(va);
    Verifier(DemarrageActif() && ![fm fileExistsAtPath:va], @"le lancement automatique est repris"); ReglerDemarrage(NO); [fm removeItemAtPath:v2 error:NULL];
    double avant = NSProcessInfo.processInfo.systemUptime; [a.fenetre close]; double ferme = NSProcessInfo.processInfo.systemUptime; while (a.fenetre && NSProcessInfo.processInfo.systemUptime - ferme < 3) Attendre(0.05); // un Mac chargé met parfois plus de 0,3 s
    printf("fenêtre fermée en %.2f s, libérée %.2f s après, animal %s\n", ferme - avant, NSProcessInfo.processInfo.systemUptime - ferme, f.panneau.visible ? "visible" : "caché"); Attendre(0.3); Verifier(!a.fenetre && f.panneau.visible, @"fermer la fenêtre laisse l'animal");
    double debut = NSProcessInfo.processInfo.systemUptime, c = CPU(); long n = f.images; f.tics = 0; f.duree = f.dureeDessin = 0; f.balade = YES; Attendre(5); f.balade = NO;
    double u = NSProcessInfo.processInfo.systemUptime - debut; printf("en mouvement : %.1f %% d'un coeur, %.0f images/s, %.0f appels/s de %.1f ms dont dessin %.1f ms\n", (CPU() - c) / u * 100, (f.images - n) / u, f.tics / u, f.duree / f.tics * 1000, f.dureeDessin / f.tics * 1000);
    Attendre(10); c = CPU(); n = f.images; Attendre(4); printf("endormi : %.1f %% d'un coeur, %.0f images/s\n%d échec(s)\n", (CPU() - c) / 4 * 100, (f.images - n) / 4., Echecs); return Echecs;
}

int main(int argc, const char **argv)
{
    @autoreleasepool
    {
        NSArray<NSString *> *v = NSProcessInfo.processInfo.arguments; if (!PreparerJS()) return 1;
        if (v.count == 3 && [v[1] isEqual:@"--planche"]) return Planche(v[2]);
        BOOL essai = v.count == 3 && [v[1] isEqual:@"--essai"]; NSString *d = [NSSearchPathForDirectoriesInDomains(NSApplicationSupportDirectory, NSUserDomainMask, YES).firstObject stringByAppendingPathComponent:@"Nebulou"];
        if (essai) d = [NSTemporaryDirectory() stringByAppendingPathComponent:NSUUID.UUID.UUIDString];
        else
        {
            Reprendre([d.stringByDeletingLastPathComponent stringByAppendingPathComponent:@"ChatCurseur"], d);
            ReprendreDemarrage([CheminAgent().stringByDeletingLastPathComponent stringByAppendingPathComponent:@"fr.nebuliris.ChatCurseur.plist"]);
        }
        [NSApplication sharedApplication]; NSApp.activationPolicy = NSApplicationActivationPolicyAccessory; Moi = [[App alloc] initAvecDossier:d];
        if (essai) { [NSApp finishLaunching]; return Essai(Moi, v[2], d); }
        NSApp.delegate = Moi; [NSApp run];
    }
    return 0;
}
