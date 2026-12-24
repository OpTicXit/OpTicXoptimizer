# Marca OpTicX

Todo sale de tres originales vectoriales, dibujados para OpTicX sin fuentes ni recursos de terceros:

- `Brand.xaml`: isotipo «Cristal X» (principal con biseles, plano, blanco, negro) y logotipo (letras con trazos propios; la X lleva el degradado).
- `Playbook.xaml`: dibujos de los botones de perfil en AME Wizard.
- `Wallpaper.xaml`: fondo de pantalla oficial (1920×1080 unidades) y su capa de luz.

Para regenerar los archivos:

```
dotnet run --project tools/OpTicX.Build -- --render-brand
```

| Archivo | Uso |
|---|---|
| `OpTicX.ico` (16, 20, 24, 32, 40, 48, 64, 256) | Icono del ejecutable (`ApplicationIcon`), de la ventana y de los accesos directos |
| `splash.png` | Imagen fija del logo; la app ya no la usa al arrancar (la intro es `IntroWindow`, animada) |
| `png/isotype-<n>.png` (16 a 512; plano hasta 24) | Isotipo suelto para documentos y la web |
| `png/isotype-white-512.png`, `png/isotype-black-512.png` | Versiones monocromas |
| `png/logo-dark.png`, `png/logo-light.png` | Logotipo para fondo oscuro y claro |
| `playbook/playbook.png` (256×256) | Imagen de la playbook en AME Wizard |
| `playbook/profile-<perfil>.png` (128×128) | Dibujos de los botones de perfil en AME Wizard; el degradado lo pone `PlaybookGenerator.ButtonColors` |
| `wallpaper/OpTicX-wallpaper-<w>x<h>.jpg` (3840×2160, 2560×1440, 1920×1080) | Fondo que ponen la playbook y Ajustes → Personalización de Windows |

La app usa `Brand.xaml` directamente (barra lateral, bienvenida).
