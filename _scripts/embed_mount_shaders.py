"""
Incrusta el código fuente de los shaders del mount (sbox/gtasa_mount/Assets/shaders/*.shader) en
sbox/gtasa_mount/Code/Materials/Generated/ShaderSources.cs. Adaptado de nfsc2sbox/_scripts/embed_mount_shaders.py.

Por qué: en el editor, FileSystem.Mounted ve la carpeta Assets del mount; en el cliente de s&box (Sandbox u otro
juego que monte gtasa) solo se carga el código del mount, no sus assets (LECCIONES_NFSC.md §3.3). Con la fuente
incrustada, el mount compila el shader en el cliente con Shader.CompileAsync igual que en el editor.

Uso:  python -I _scripts/embed_mount_shaders.py   (correrlo después de cambiar cualquier .shader del mount)
"""
import os

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SRC = os.path.join(ROOT, "sbox", "gtasa_mount", "Assets", "shaders")
DST = os.path.join(ROOT, "sbox", "gtasa_mount", "Code", "Materials", "Generated", "ShaderSources.cs")


def main():
    shaders = sorted(f for f in os.listdir(SRC) if f.endswith(".shader"))
    lines = [
        "// GENERADO por _scripts/embed_mount_shaders.py desde sbox/gtasa_mount/Assets/shaders. No editar aquí: editar el",
        "// .shader y volver a correr el script.",
        "namespace GtaSa.Mount;",
        "",
        "/// <summary>Fuente de los shaders del mount, para el cliente (que no monta la carpeta Assets del mount).</summary>",
        "public static class ShaderSources",
        "{",
        "\t/// <summary>Fuente por ruta (<c>shaders/&lt;nombre&gt;.shader</c>), o null.</summary>",
        "\tpublic static string Get( string path ) => path switch",
        "\t{",
    ]
    for f in shaders:
        lines.append(f'\t\t"shaders/{f}" => {ident(f)},')
    lines += ["\t\t_ => null,", "\t};", ""]
    for f in shaders:
        text = open(os.path.join(SRC, f), encoding="utf-8").read().replace("\r\n", "\n")
        lines.append(f"\tconst string {ident(f)} = @\"" + text.replace('"', '""') + "\";")
        lines.append("")
    lines.append("}")
    os.makedirs(os.path.dirname(DST), exist_ok=True)
    with open(DST, "w", encoding="utf-8", newline="\n") as out:
        out.write("\n".join(lines) + "\n")
    print(f"{len(shaders)} shaders incrustados en {os.path.relpath(DST, ROOT)}")


def ident(name):
    base = os.path.splitext(name)[0]
    return "".join(p.capitalize() for p in base.split("_"))


if __name__ == "__main__":
    main()
