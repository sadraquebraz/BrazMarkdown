# BRAZ MARKDOWN

Editor e visualizador de arquivos Markdown para Windows, com preview em tempo real, tema Darcula, inserção rápida de elementos via `/` (estilo Notion) e instalador `.msi`.

## Estrutura

- `BrazMarkdown/` — aplicativo WPF (.NET 9)
- `installer/` — script WiX (`Product.wxs`) e ícones usados para gerar o instalador

## Build

```bash
cd BrazMarkdown
dotnet publish -c Release -r win-x64 --self-contained true
```

## Gerar o instalador

```bash
cd installer
wix build Product.wxs -ext WixToolset.UI.wixext -d PublishDir="../BrazMarkdown/bin/Release/net9.0-windows/win-x64/publish" -arch x64 -out BrazMarkdown-Setup.msi
```
