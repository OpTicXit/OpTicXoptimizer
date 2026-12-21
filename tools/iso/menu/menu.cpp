// OpTicX menu shown before Microsoft's Setup when booting from the USB: language, edition and profile on animated cards.
// A corner panel shows the PC's parts live, and stays while Setup copies Windows ("menu.exe --panel", started by this program).
// It only writes X:\Autounattend.xml (which image to install) and removes answer files left by a USB tool. The disk is always chosen in Setup.
// winpeshl.ini starts Setup when this program ends, however it ends: Esc on the first page leads to the normal installer.
// "menu.exe --demo" runs it on a normal PC: nothing is written or started.
#define UNICODE
#define NOMINMAX
#include <windows.h>
#include <windowsx.h>
#include <algorithm>
using std::min; using std::max;
#include <gdiplus.h>
#include <cmath>
#include <string>
#include <vector>
#include "parts.h"
#pragma comment(lib, "gdiplus.lib")
#pragma comment(lib, "gdi32.lib")
#pragma comment(lib, "user32.lib")
using namespace Gdiplus;

struct Item { std::wstring title, text; Color a; float hover = 0; RectF at; };
struct Page { std::wstring title, hint; std::vector<Item> items; };

static bool demo, quit;
static int step, focus, lang, edition, profile = 0, use = -1;   // lang 0 es, 1 en · edition 0 Home SL, 1 Pro · use 0 laptop, 1 desktop
static ULONGLONG enteredAt;
static Page page;
static Bitmap* background;
static int W, H;
static float S = 1;   // scale over a 1920x1080 design

static const Color CYAN_(255, 8, 201, 245), BLUE_(255, 22, 139, 255), DEEP(255, 31, 95, 224), VIOLET(255, 118, 85, 247), PINK(255, 196, 70, 232);
static std::wstring T(const wchar_t* es, const wchar_t* en) { return lang ? en : es; }

static void Enter(int s)
{
    step = s; focus = 0; enteredAt = GetTickCount64(); page = Page();
    if (s == 0)
    {
        page.title = L"Elige el idioma de Windows"; page.hint = L"Choose the language of Windows";
        page.items = { { L"Español", L"Windows en español (Latinoamérica)", CYAN_ }, { L"English", L"Windows in English (United States)", BLUE_ } };
        focus = lang;
    }
    else if (s == 1)
    {
        page.title = T(L"¿Qué edición tiene tu licencia?", L"Which edition is your licence for?");
        page.hint = T(L"Elige la que traía tu PC para que Windows se active solo. OpTicX no incluye licencias.", L"Pick the one your PC came with so Windows activates by itself. OpTicX includes no licences.");
        page.items = { { L"Home Single Language", T(L"La que traen muchos portátiles de fábrica.", L"The one many laptops come with."), BLUE_ },
                       { L"Pro", T(L"Con escritorio remoto, BitLocker y directivas. Necesita su propia licencia.", L"With Remote Desktop, BitLocker and policies. Needs its own licence."), VIOLET } };
        focus = edition;
    }
    else if (s == 2)
    {
        page.title = T(L"Elige tu perfil de OpTicX", L"Choose your OpTicX profile");
        page.hint = T(L"Al entrar en Windows podrás revisarlo, cambiarlo o saltarlo. Nada se aplica sin tu permiso.", L"In Windows you can review it, change it or skip it. Nothing is applied without your permission.");
        page.items = { { T(L"Seguro", L"Safe"), T(L"Solo ajustes de bajo riesgo. El mejor para empezar.", L"Low-risk settings only. The best start."), CYAN_ },
                       { T(L"Competitivo", L"Competitive"), T(L"Más ajustes para jugar, sin quitar funciones importantes.", L"More gaming settings, keeping the important features."), BLUE_ },
                       { T(L"Extremo", L"Extreme"), T(L"Muchos cambios. Lee los avisos antes de aplicarlo.", L"Many changes. Read the warnings before applying."), DEEP },
                       { T(L"Torneo", L"Tournament"), T(L"Para un PC dedicado a competir.", L"For a PC dedicated to competing."), VIOLET },
                       { L"Hardcore", T(L"Lo más agresivo. Solo si sabes lo que haces.", L"The most aggressive. Only if you know what you are doing."), PINK } };
        focus = profile;
    }
    else if (s == 3)
    {
        page.title = T(L"¿Dónde vas a usar este PC?", L"Where will you use this PC?");
        page.hint = T(L"OpTicX ajusta el perfil a tu elección. Podrás cambiarla al entrar en Windows.", L"OpTicX fits the profile to your choice. You can change it in Windows.");
        page.items = { { T(L"Portátil", L"Laptop"), T(L"Cuida la batería: sin los ajustes que gastan más o dan más calor.", L"Looks after the battery: without the settings that use more power or give more heat."), CYAN_ },
                       { T(L"Escritorio", L"Desktop"), T(L"Siempre enchufado: el perfil completo, con más consumo y calor.", L"Always plugged in: the full profile, with higher power use and heat."), VIOLET } };
        focus = use >= 0 ? use : parts::laptop ? 0 : 1;
    }
    else
    {
        static const wchar_t* es[] = { L"Seguro", L"Competitivo", L"Extremo", L"Torneo", L"Hardcore" };
        static const wchar_t* en[] = { L"Safe", L"Competitive", L"Extreme", L"Tournament", L"Hardcore" };
        page.title = std::wstring(L"Windows 11 ") + (edition ? L"Pro" : L"Home SL") + L" + " + T(es[profile], en[profile]) + (use ? T(L", escritorio", L", desktop") : T(L", portátil", L", laptop"));
        page.hint = T(L"Ahora se abre el instalador de Microsoft. Allí eliges el disco: comprueba bien cuál es, porque lo que borres no se recupera.\nLa copia puede quedarse un rato en el mismo porcentaje. Es normal; no apagues el PC.",
                      L"Microsoft's installer opens now. You choose the disk there: check it carefully, because what you delete cannot be recovered.\nThe copy may stay on one percentage for a while. That is normal; don't turn off the PC.");
        page.items = { { T(L"Continuar", L"Continue"), T(L"Abrir el instalador", L"Open the installer"), CYAN_ }, { T(L"Volver", L"Back"), T(L"Cambiar algo", L"Change something"), VIOLET } };
    }
    const int n = (int)page.items.size();
    const float gap = 28 * S, w = min(420 * S, (W - 160 * S - gap * (n - 1)) / n), h = (s == 4 ? 150 : 300) * S;
    const float x0 = (W - n * w - (n - 1) * gap) / 2, y0 = H * (s == 4 ? 0.60f : 0.46f);
    for (int i = 0; i < n; i++) page.items[i].at = RectF(x0 + i * (w + gap), y0, w, h);
}

// Rufus's checkboxes leave an answer file of their own on the USB, and Setup copies it over ours in the installed Windows. Only on our own USB.
static void DropForeignAnswer()
{
    const DWORD drives = GetLogicalDrives();
    for (int i = 0; i < 26; i++)
    {
        if (!(drives >> i & 1)) continue;
        const std::wstring sources = std::wstring(1, wchar_t(L'A' + i)) + L":\\sources\\";
        if (GetFileAttributesW((sources + L"opticx.txt").c_str()) != INVALID_FILE_ATTRIBUTES)
            DeleteFileW((sources + L"$OEM$\\$$\\Panther\\unattend.xml").c_str());
    }
}

// The USB can show up only after Setup starts, so the panel keeps looking too. Setup copies that file at the end.
static DWORD WINAPI GuardAnswer(void*) { SetErrorMode(SEM_FAILCRITICALERRORS); for (;;) { DropForeignAnswer(); Sleep(2000); } }

// Which image to install; the answer file inside the image has the rest, and Setup copies this one over it, so both go together.
static bool WriteAnswer()
{
    const int index = (lang * 2 + edition) * 5 + profile + 1;   // order of build-iso.ps1
    std::string xml;
    HANDLE in = CreateFileW(L"X:\\OpTicX\\unattend.xml", GENERIC_READ, FILE_SHARE_READ, nullptr, OPEN_EXISTING, 0, nullptr);
    if (in == INVALID_HANDLE_VALUE) return false;
    char buf[4096]; DWORD got;
    while (ReadFile(in, buf, sizeof buf, &got, nullptr) && got) xml.append(buf, got);
    CloseHandle(in);
    const std::string mark = "<!--WINDOWSPE-->";
    const auto at = xml.find(mark);
    if (at == std::string::npos) return false;
    xml.replace(at, mark.size(),
        "<settings pass=\"windowsPE\"><component name=\"Microsoft-Windows-Setup\" processorArchitecture=\"amd64\" publicKeyToken=\"31bf3856ad364e35\" language=\"neutral\" versionScope=\"nonSxS\" xmlns:wcm=\"http://schemas.microsoft.com/WMIConfig/2002/State\">"
        "<UserData><ProductKey><Key /></ProductKey></UserData>"   // empty: Setup complains when the element is missing
        "<ImageInstall><OSImage><InstallFrom><MetaData wcm:action=\"add\"><Key>/IMAGE/INDEX</Key><Value>" + std::to_string(index) + "</Value></MetaData></InstallFrom></OSImage></ImageInstall></component></settings>");
    // For the welcome in Windows, which reads it once.
    const std::string useMark = "<!--USE-->"; const auto useAt = xml.find(useMark);
    if (useAt != std::string::npos) xml.replace(useAt, useMark.size(), std::string("<RunSynchronousCommand wcm:action=\"add\"><Order>2</Order><Path>cmd.exe /c echo ")
        + (use ? "desktop" : "laptop") + "&gt;%WINDIR%\\Setup\\OpTicX\\use.txt</Path><Description>OpTicX use</Description></RunSynchronousCommand>");
    HANDLE out = CreateFileW(L"X:\\Autounattend.xml", GENERIC_WRITE, 0, nullptr, CREATE_ALWAYS, 0, nullptr);
    if (out == INVALID_HANDLE_VALUE) return false;
    DWORD put = 0; const bool ok = WriteFile(out, xml.data(), (DWORD)xml.size(), &put, nullptr) && put == xml.size();
    CloseHandle(out);
    if (!ok) DeleteFileW(L"X:\\Autounattend.xml");
    return ok;
}

static void Choose(int i)
{
    if (step == 0) { lang = i; Enter(1); }
    else if (step == 1) { edition = i; Enter(2); }
    else if (step == 2) { profile = i; Enter(3); }
    else if (step == 3) { use = i; Enter(4); }
    else if (i == 1) Enter(3);
    else { if (!demo) WriteAnswer(); quit = true; }   // without the file Setup shows its own list
}

static float Ease(float t) { t = max(0.f, min(1.f, t)); return 1 - powf(1 - t, 4); }
static Color Fade(Color c, float a) { return Color((BYTE)(c.GetA() * max(0.f, min(1.f, a))), c.GetR(), c.GetG(), c.GetB()); }

static void Diamond(Graphics& g, float cx, float cy, float r, Color c, float alpha)
{
    PointF top[] = { { cx, cy - r }, { cx + r, cy }, { cx - r, cy } }, low[] = { { cx - r, cy }, { cx + r, cy }, { cx, cy + r } };
    SolidBrush b(Fade(c, alpha)), light(Fade(Color(255, 255, 255), alpha * 0.2f)), dark(Fade(Color(0, 0, 0), alpha * 0.15f));
    g.FillPolygon(&b, top, 3); g.FillPolygon(&light, top, 3); g.FillPolygon(&b, low, 3); g.FillPolygon(&dark, low, 3);
}

static void Rounded(GraphicsPath& p, RectF r, float d)
{
    p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.GetRight() - d, r.Y, d, d, 270, 90);
    p.AddArc(r.GetRight() - d, r.GetBottom() - d, d, d, 0, 90); p.AddArc(r.X, r.GetBottom() - d, d, d, 90, 90); p.CloseFigure();
}

// The two pictures of the "where" page, on a 120x80 drawing.
static void Picture(Graphics& g, bool desktop, float x, float y, float k, float a)
{
    auto fill = [&](Color c, std::initializer_list<PointF> pts) { std::vector<PointF> v; for (auto& p : pts) v.push_back(PointF(x + p.X * k, y + p.Y * k)); SolidBrush b(Fade(c, a)); g.FillPolygon(&b, v.data(), (int)v.size()); };
    auto box = [&](Color c, float l, float t, float w, float h, float d) { GraphicsPath p; Rounded(p, RectF(x + l * k, y + t * k, w * k, h * k), max(0.1f, d * k)); SolidBrush b(Fade(c, a)); g.FillPath(&b, &p); };
    const Color screen(255, 10, 16, 36);
    if (!desktop)
    {
        box(BLUE_, 17, 8, 86, 54, 10); box(screen, 23, 14, 74, 41, 2);
        Diamond(g, x + 60 * k, y + 34 * k, 10 * k, CYAN_, a);
        fill(VIOLET, { { 6, 62 }, { 114, 62 }, { 108, 71 }, { 12, 71 } });
        fill(Color(70, 255, 255, 255), { { 50, 62 }, { 70, 62 }, { 70, 65 }, { 50, 65 } });
        return;
    }
    fill(DEEP, { { 36, 55 }, { 46, 55 }, { 46, 66 }, { 58, 66 }, { 58, 71 }, { 24, 71 }, { 24, 66 }, { 36, 66 } });
    box(BLUE_, 4, 10, 74, 46, 10); box(screen, 10, 16, 62, 34, 2);
    Diamond(g, x + 41 * k, y + 33 * k, 9 * k, CYAN_, a);
    box(VIOLET, 84, 10, 32, 61, 8); box(screen, 91, 17, 18, 4, 1); box(screen, 91, 25, 18, 4, 1);
    Diamond(g, x + 100 * k, y + 54 * k, 7 * k, CYAN_, a);
}

// The PC's parts, live. Returns the height it needs.
static float Panel(Graphics& g, float x, float y, float w, float k, float a)
{
    static float bars[16]; static const Color cs[] = { CYAN_, BLUE_, DEEP, VIOLET, PINK };
    const auto list = parts::Get(); const float row = 37 * k, pad = 16 * k, h = pad * 2 + 24 * k + row * list.size();
    const double now = GetTickCount64() / 1000.0;
    GraphicsPath p; Rounded(p, RectF(x, y, w, h), 22 * k);
    SolidBrush back(Fade(Color(215, 13, 20, 38), a)); g.FillPath(&back, &p);
    FontFamily ui(L"Segoe UI"); Font head(&ui, 16 * k, FontStyleBold, UnitPixel), text(&ui, 15 * k, FontStyleRegular, UnitPixel), num(&ui, 15 * k, FontStyleBold, UnitPixel);
    SolidBrush white(Fade(Color(255, 240, 246, 255), a)), soft(Fade(Color(255, 176, 192, 220), a)), rail(Fade(Color(40, 255, 255, 255), a));
    const float beat = (float)(sin(now * 4) * 0.5 + 0.5);
    Diamond(g, x + pad + 6 * k, y + pad + 10 * k, (5 + 2 * beat) * k, CYAN_, a);
    g.DrawString(T(L"Analizando tu PC", L"Analysing your PC").c_str(), -1, &head, PointF(x + pad + 18 * k, y + pad - 2 * k), &white);
    const float sweep = (float)fmod(now * 0.6, 1.4) - 0.2f;   // a light that runs over the rows
    for (size_t i = 0; i < list.size() && i < 16; i++)
    {
        const Part& q = list[i]; const float ty = y + pad + 28 * k + i * row, in = w - 2 * pad; const Color c = cs[q.kind];
        static const wchar_t* es[] = { L"CPU", L"RAM", L"GPU", L"Disco", L"Batería" }; static const wchar_t* en[] = { L"CPU", L"RAM", L"GPU", L"Disk", L"Battery" };
        StringFormat one(StringFormatFlagsNoWrap); one.SetTrimming(StringTrimmingEllipsisCharacter); StringFormat right(StringFormatFlagsNoWrap); right.SetAlignment(StringAlignmentFar);
        g.DrawString(T(es[q.kind], en[q.kind]).c_str(), -1, &num, PointF(x + pad - 3 * k, ty), &white);
        g.DrawString(q.name.c_str(), -1, &text, RectF(x + pad + 62 * k, ty, in - 62 * k - (q.value.empty() ? 0 : 78 * k), 24 * k), &one, &soft);
        g.DrawString(q.value.c_str(), -1, &num, RectF(x + w - pad - 100 * k, ty, 103 * k, 24 * k), &right, &white);
        bars[i] += (q.bar - bars[i]) * 0.15f;
        const float by = ty + 25 * k; g.FillRectangle(&rail, x + pad, by, in, 3 * k);
        SolidBrush fill(Fade(c, a)); g.FillRectangle(&fill, x + pad, by, in * max(0.f, min(1.f, bars[i])), 3 * k);
        const float d = fabsf(sweep - (float)i / max<size_t>(1, list.size())); if (d < 0.2f) { SolidBrush glow(Fade(c, a * (1 - d / 0.2f) * 0.6f)); g.FillRectangle(&glow, x + pad, by, in, 3 * k); }
    }
    return h;
}

static void Paint(HDC dc)
{
    Graphics g(dc);
    if (background) g.DrawImage(background, 0, 0); else g.Clear(Color(255, 5, 9, 20));
    g.SetSmoothingMode(SmoothingModeAntiAlias); g.SetTextRenderingHint(TextRenderingHintAntiAliasGridFit);
    const double now = GetTickCount64() / 1000.0;
    const float in = (GetTickCount64() - enteredAt) / 1000.f;

    SolidBrush veil(Color(120, 4, 7, 16)); g.FillRectangle(&veil, 0, 0, W, H);   // text stays readable over the light

    // Light travelling: in along the white beam, out in colours.
    for (int i = 0; i < 26; i++)
    {
        const double t = fmod(now * (0.10 + 0.012 * (i % 5)) + i * 0.137, 1.0);
        const float r = (1.4f + i % 3) * S;
        if (i % 3 == 0) { const float x = (float)(t * W / 2); SolidBrush b(Fade(Color(255, 225, 245, 255), (float)sin(t * 3.14159) * 0.9f)); g.FillEllipse(&b, x, (float)(H / 2 + (W / 2 - x) * 0.14 * H / 1080 * 1920 / W) - r, 2 * r, 2 * r); }
        else
        {
            const double a = (-24 + 48 * fmod(i * 0.618, 1.0)); const Color cs[] = { CYAN_, BLUE_, DEEP, VIOLET, PINK };
            const double d = t * W * 0.55, rad = a * 3.14159 / 180;
            SolidBrush b(Fade(cs[(int)((a + 24) / 48 * 4.99)], (float)sin(t * 3.14159) * 0.9f)); g.FillEllipse(&b, (float)(W / 2 + cos(rad) * d) - r, (float)(H / 2 + sin(rad) * d) - r, 2 * r, 2 * r);
        }
    }

    // The isotype closes on every page and then breathes.
    const float e = Ease(in / 0.7f), open = (1 - e) * 60 * S + (float)(sin(now * 1.6) * 0.5 + 0.5) * 5 * S;
    const float cx = W / 2.f, cy = H * 0.16f, r = 40 * S, off = 47 * S + open;
    Diamond(g, cx, cy - off, r, CYAN_, e); Diamond(g, cx + off, cy, r, BLUE_, e); Diamond(g, cx, cy + off, r, VIOLET, e); Diamond(g, cx - off, cy, r, DEEP, e);

    FontFamily ui(L"Segoe UI");
    Font big(&ui, 46 * S, FontStyleBold, UnitPixel), mid(&ui, 27 * S, FontStyleBold, UnitPixel), small_(&ui, 20 * S, FontStyleRegular, UnitPixel), tiny(&ui, 17 * S, FontStyleRegular, UnitPixel);
    StringFormat center; center.SetAlignment(StringAlignmentCenter);
    const float t1 = Ease((in - 0.10f) / 0.5f), t2 = Ease((in - 0.18f) / 0.5f);
    SolidBrush white(Fade(Color(255, 240, 246, 255), t1)), soft(Fade(Color(255, 176, 192, 220), t2));
    g.DrawString(page.title.c_str(), -1, &big, RectF(W * 0.05f, H * 0.285f + (1 - t1) * 24 * S, W * 0.9f, 70 * S), &center, &white);
    g.DrawString(page.hint.c_str(), -1, &small_, RectF(W * 0.17f, H * 0.36f + (1 - t2) * 24 * S, W * 0.66f, 130 * S), &center, &soft);

    for (int i = 0; i < (int)page.items.size(); i++)
    {
        Item& it = page.items[i];
        it.hover += ((i == focus ? 1.f : 0.f) - it.hover) * 0.22f;
        const float a = Ease((in - 0.26f - i * 0.07f) / 0.5f);
        RectF q = it.at; q.Y += (1 - a) * 40 * S - it.hover * 8 * S;
        GraphicsPath p; Rounded(p, q, 28 * S);
        SolidBrush fill(Fade(Color(225, 13, 20, 38), a)), tint(Fade(it.a, a * (0.05f + 0.16f * it.hover)));
        g.FillPath(&fill, &p); g.FillPath(&tint, &p);
        Pen edge(Fade(it.a, a * (0.28f + 0.72f * it.hover)), (1 + 1.4f * it.hover) * S); g.DrawPath(&edge, &p);
        const bool act = step == 4; const float pad = 28 * S;
        if (step == 3) Picture(g, i == 1, q.X + pad - 4 * S, q.Y + pad - 6 * S, 1.3f * S * (1 + 0.05f * it.hover), a);
        else if (!act) Diamond(g, q.X + pad + 18 * S, q.Y + pad + 20 * S, (18 + 3 * it.hover) * S, it.a, a);
        SolidBrush name(Fade(Color(255, 240, 246, 255), a)), text(Fade(Color(255, 176, 192, 220), a));
        const float y = q.Y + pad + (act ? 0 : step == 3 ? 100 * S : 62 * S);
        RectF box, room(0, 0, q.Width - 2 * pad, 400 * S); g.MeasureString(it.title.c_str(), -1, &mid, room, &box);   // long names take two lines
        g.DrawString(it.title.c_str(), -1, &mid, RectF(q.X + pad, y, room.Width, box.Height + 4), nullptr, &name);
        g.DrawString(it.text.c_str(), -1, &small_, RectF(q.X + pad, y + box.Height + 6 * S, room.Width, q.GetBottom() - y - box.Height - 6 * S), nullptr, &text);
    }
    static const ULONGLONG born = GetTickCount64(); const float k = max(S, 0.72f);
    Panel(g, W - 490 * k, 20 * k, 470 * k, k, Ease((GetTickCount64() - born) / 900.f));
    SolidBrush keys(Fade(Color(255, 130, 146, 176), t2));
    g.DrawString(step == 0 ? L"Ratón, o flechas y Enter   ·   Esc: instalador normal de Microsoft / Microsoft's normal installer"
                           : T(L"Ratón, o flechas y Enter   ·   Esc: volver", L"Mouse, or arrows and Enter   ·   Esc: back").c_str(), -1, &tiny, RectF(0, H - 56 * S, (float)W, 30 * S), &center, &keys);
}

static int Hit(int x, int y) { for (int i = 0; i < (int)page.items.size(); i++) if (page.items[i].at.Contains((float)x, (float)y)) return i; return -1; }

static LRESULT CALLBACK Proc(HWND w, UINT m, WPARAM a, LPARAM b)
{
    switch (m)
    {
    case WM_ERASEBKGND: return 1;
    case WM_TIMER: InvalidateRect(w, nullptr, FALSE); return 0;
    case WM_PAINT:
    {
        PAINTSTRUCT ps; HDC dc = BeginPaint(w, &ps), mem = CreateCompatibleDC(dc); HBITMAP bmp = CreateCompatibleBitmap(dc, W, H); HGDIOBJ old = SelectObject(mem, bmp);
        Paint(mem); BitBlt(dc, 0, 0, W, H, mem, 0, 0, SRCCOPY);
        SelectObject(mem, old); DeleteObject(bmp); DeleteDC(mem); EndPaint(w, &ps); return 0;
    }
    case WM_MOUSEMOVE: { const int i = Hit(GET_X_LPARAM(b), GET_Y_LPARAM(b)); if (i >= 0) focus = i; SetCursor(LoadCursor(nullptr, i >= 0 ? IDC_HAND : IDC_ARROW)); return 0; }
    case WM_SETCURSOR: return TRUE;
    case WM_LBUTTONUP: { const int i = Hit(GET_X_LPARAM(b), GET_Y_LPARAM(b)); if (i >= 0) Choose(i); break; }
    case WM_KEYDOWN:
    {
        const int n = (int)page.items.size();
        if (a == VK_RIGHT || a == VK_DOWN || a == VK_TAB) focus = (focus + 1) % n;
        else if (a == VK_LEFT || a == VK_UP) focus = (focus + n - 1) % n;
        else if ((a == VK_RETURN || a == VK_SPACE) && !(b & 0x40000000)) Choose(focus);   // a held key must not run through the pages
        else if (a == VK_ESCAPE || a == VK_BACK) { if (step) Enter(step - 1); else quit = true; }
        break;
    }
    case WM_CLOSE: quit = true; break;
    default: return DefWindowProcW(w, m, a, b);
    }
    if (quit) PostQuitMessage(0);
    return 0;
}

static LRESULT CALLBACK PanelProc(HWND w, UINT m, WPARAM a, LPARAM b)
{
    if (m == WM_ERASEBKGND) return 1;
    if (m == WM_TIMER)
    {
        InvalidateRect(w, nullptr, FALSE);   // stays above Setup, which opens later
        SetWindowPos(w, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE); return 0;
    }
    if (m != WM_PAINT) return DefWindowProcW(w, m, a, b);
    RECT r; GetClientRect(w, &r); const float k = r.right / 470.f; float h;
    PAINTSTRUCT ps; HDC dc = BeginPaint(w, &ps), mem = CreateCompatibleDC(dc); HBITMAP bmp = CreateCompatibleBitmap(dc, r.right, r.bottom); HGDIOBJ old = SelectObject(mem, bmp);
    { Graphics g(mem); g.Clear(Color(255, 13, 20, 38)); g.SetSmoothingMode(SmoothingModeAntiAlias); g.SetTextRenderingHint(TextRenderingHintAntiAliasGridFit); h = Panel(g, 0, 0, (float)r.right, k, 1); }
    BitBlt(dc, 0, 0, r.right, r.bottom, mem, 0, 0, SRCCOPY); SelectObject(mem, old); DeleteObject(bmp); DeleteDC(mem); EndPaint(w, &ps);
    if ((int)h != r.bottom) SetWindowPos(w, nullptr, 0, 0, r.right, (int)h, SWP_NOMOVE | SWP_NOZORDER | SWP_NOACTIVATE);
    return 0;
}

// "--panel": only the parts, in the corner while Setup works. Clicks go through it. It ends when Setup restarts the PC.
static void RunPanel(HINSTANCE inst)
{
    const float k = max(S, 0.72f);
    WNDCLASSW c = {}; c.lpfnWndProc = PanelProc; c.hInstance = inst; c.lpszClassName = L"OpTicXPanel"; RegisterClassW(&c);
    HWND w = CreateWindowExW(WS_EX_TOPMOST | WS_EX_LAYERED | WS_EX_TRANSPARENT | WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW, c.lpszClassName, L"OpTicX", WS_POPUP, W - (int)(490 * k), (int)(20 * k), (int)(470 * k), (int)(100 * k), nullptr, nullptr, inst, nullptr);
    if (!w) return;
    SetLayeredWindowAttributes(w, 0, 235, LWA_ALPHA); ShowWindow(w, SW_SHOWNOACTIVATE); SetTimer(w, 1, 100, nullptr);
    MSG m; while (GetMessageW(&m, nullptr, 0, 0) > 0) DispatchMessageW(&m);
}

static void Shot(const std::wstring& file)   // --shot <folder>: one picture per page, to look at the design
{
    Bitmap b(W, H, PixelFormat24bppRGB); { Graphics g(&b); HDC dc = g.GetHDC(); Paint(dc); g.ReleaseHDC(dc); }
    CLSID png; CLSIDFromString(L"{557CF406-1A04-11D3-9A73-0000F81EF32E}", &png); const Status st = b.Save(file.c_str(), &png); if (st != Ok) ExitProcess(100 + st);
}

int WINAPI wWinMain(HINSTANCE inst, HINSTANCE, LPWSTR line, int)
{
    const std::wstring args = line; demo = args.find(L"--demo") != std::wstring::npos; const auto shot = args.find(L"--shot ");
    if (shot != std::wstring::npos) demo = true;
    const bool panel = args.find(L"--panel") != std::wstring::npos;
    if (!demo)
    {
        if (!panel) DeleteFileW(L"X:\\Autounattend.xml");   // Rufus's, if any; its silent install erases the first disk without asking
        CreateThread(nullptr, 0, GuardAnswer, nullptr, 0, nullptr);
    }
    SetProcessDPIAware();
    GdiplusStartupInput gi; ULONG_PTR token = 0;
    if (GdiplusStartup(&token, &gi, nullptr) == Ok)
    {
        W = shot != std::wstring::npos ? 1366 : GetSystemMetrics(SM_CXSCREEN); H = shot != std::wstring::npos ? 768 : GetSystemMetrics(SM_CYSCREEN);
        S = min(W / 1920.f, H / 1080.f);
        wchar_t self[MAX_PATH]; GetModuleFileNameW(nullptr, self, MAX_PATH);
        const std::wstring dir(self, wcsrchr(self, L'\\') - self);
        {
            Bitmap art((dir + L"\\background.jpg").c_str());
            if (art.GetLastStatus() == Ok) { background = new Bitmap(W, H, PixelFormat32bppPARGB); Graphics g(background); g.SetInterpolationMode(InterpolationModeHighQualityBicubic); g.DrawImage(&art, 0, 0, W, H); }
        }
        if (panel) { lang = args.find(L"--en") != std::wstring::npos; CreateThread(nullptr, 0, parts::Loop, nullptr, 0, nullptr); RunPanel(inst); return 0; }
        if (shot == std::wstring::npos) CreateThread(nullptr, 0, parts::Loop, nullptr, 0, nullptr); else { parts::Sample(); Sleep(400); parts::Sample(); }
        Enter(0);
        if (shot != std::wstring::npos)
            for (int s = 0; s < 5; s++) { lang = s ? args.find(L"--en ") != std::wstring::npos : 0; profile = 1; if (s == 4) use = 0; Enter(s); enteredAt -= 5000; for (int k = 0; k < 40; k++) page.items[focus].hover += (1 - page.items[focus].hover) * 0.22f; Shot(args.substr(shot + 7) + L"\\menu" + std::to_wstring(s) + L".png"); }
        else
        {
            WNDCLASSW c = {}; c.lpfnWndProc = Proc; c.hInstance = inst; c.lpszClassName = L"OpTicXMenu"; RegisterClassW(&c);
            HWND w = CreateWindowExW(0, c.lpszClassName, L"OpTicX", WS_POPUP | WS_VISIBLE, 0, 0, W, H, nullptr, nullptr, inst, nullptr);
            if (w)
            {
                SetForegroundWindow(w); SetFocus(w); SetTimer(w, 1, 33, nullptr);
                MSG m; while (GetMessageW(&m, nullptr, 0, 0) > 0) { TranslateMessage(&m); DispatchMessageW(&m); }
                DestroyWindow(w);
                if (!demo)   // stays in the corner while Setup, which starts next, does its work
                {
                    std::wstring cmd = L"\"" + std::wstring(self) + L"\" --panel" + (lang ? L" --en" : L"");
                    STARTUPINFOW si = { sizeof si }; PROCESS_INFORMATION pi;
                    if (CreateProcessW(nullptr, &cmd[0], nullptr, nullptr, FALSE, 0, nullptr, nullptr, &si, &pi)) { CloseHandle(pi.hThread); CloseHandle(pi.hProcess); }
                }
            }
        }
        delete background;
        GdiplusShutdown(token);
    }
    return 0;
}
