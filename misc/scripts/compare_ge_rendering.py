"""Run identical generated 2D and 3D scenes in two GE .NET editor kits."""
import argparse
import csv
import json
from pathlib import Path
import subprocess
import tempfile

from compare_ge_bindings import ROOT, prepare


def make_scene(dimension, stage):
    flat = dimension == "2d"
    lighting = stage == "light"
    particles = stage == "particles"
    if lighting or particles:
        stage = "base"
    lines = ["[gd_scene format=3]"]
    if not flat:
        lines += ['[sub_resource type="BoxMesh" id="Mesh"]', 'size = Vector3(0.64, 0.64, 0.64)']
    if stage == "base" and not flat:
        lines += ['[sub_resource type="StandardMaterial3D" id="Mat"]', "shading_mode = 1" if lighting else "shading_mode = 0",
                  "albedo_color = Color(1, 0.15, 0.05, 1)"]
    for index in range({"base": 0, "shader": 1, "fx": 2}[stage]):
        name = "Mat" if not index else "Glow"
        flags = "blend_add" if flat else "unshaded, blend_add, depth_draw_never"
        code = "shader_type " + ("canvas_item;" if flat else "spatial;")
        if index:
            code += f"render_mode {flags};"
        elif not flat:
            code += "render_mode unshaded;"
        code += "void fragment(){float a=0.5+0.5*sin(TIME+UV.x*15.0+UV.y*12.0);"
        if flat:
            code += "COLOR=vec4(1.0,0.1+a*0.5,0.05," + ("0.2*a" if index else "1.0") + ");}"
        else:
            code += "ALBEDO=vec3(1.0,0.1+a*0.5,0.05);" + ("ALPHA=0.2*a;" if index else "") + "}"
        lines += [f'[sub_resource type="Shader" id="S{name}"]', 'code = ' + json.dumps(code),
                  f'[sub_resource type="ShaderMaterial" id="{name}"]', f'shader = SubResource("S{name}")']
    if particles:
        lines += ['[sub_resource type="ParticleProcessMaterial" id="Dust"]',
                  'emission_shape = 3', 'gravity = Vector3(0, 0, 0)', 'direction = Vector3(0, 1, 0)',
                  'spread = 100.0', 'color = Color(1, 0.55, 0.1, 1)']
        if flat:
            lines += ['particle_flag_disable_z = true', 'emission_box_extents = Vector3(280, 140, 0)',
                      'initial_velocity_min = 20.0', 'initial_velocity_max = 35.0',
                      'scale_min = 2.0', 'scale_max = 4.0']
        else:
            lines += ['emission_box_extents = Vector3(5.6, 2.8, 0.1)', 'initial_velocity_min = 0.5',
                      'initial_velocity_max = 1.0', '[sub_resource type="QuadMesh" id="ParticleMesh"]',
                      'size = Vector2(0.08, 0.08)', 'material = SubResource("Mat")']
    lines.append('[node name="World" type="' + ("Node2D" if flat else "Node3D") + '"]')
    if flat:
        lines.append("position = Vector2(320, 180)")
    else:
        lines += ['[node name="Camera" type="Camera3D" parent="."]', 'top_level = true',
                  'position = Vector3(0, 0, 10)', 'projection = 1', 'size = 7.2', 'current = true']
    for layer in range(2 if stage == "fx" else 1):
        for x in range(-7, 8):
            for y in range(-4, 5):
                material = "Glow" if layer else "Mat"
                lines.append(f'[node name="N{layer}_{x+7}_{y+4}" type="' +
                             ("Polygon2D" if flat else "MeshInstance3D") + '" parent="."]')
                if flat:
                    lines += [f"position = Vector2({x*40}, {y*40})",
                              "polygon = PackedVector2Array(-16,-16,16,-16,16,16,-16,16)",
                              "uv = PackedVector2Array(0,0,1,0,1,1,0,1)"]
                    lines.append("color = Color(1, 0.15, 0.05, 1)" if stage == "base" else
                                 f'material = SubResource("{material}")')
                    if layer:
                        lines.append("scale = Vector2(1.4, 1.4)")
                else:
                    lines += [f"position = Vector3({x*0.8}, {y*0.8}, 0)", 'mesh = SubResource("Mesh")',
                              f'material_override = SubResource("{material}")']
                    if layer:
                        lines.append("scale = Vector3(1.4, 1.4, 1.4)")
    if lighting:
        if flat:
            lines += ['[node name="Light" type="DirectionalLight2D" parent="."]', 'energy = 0.75']
        else:
            lines += ['[node name="Light" type="DirectionalLight3D" parent="."]',
                      'rotation = Vector3(-0.38, 0.4, 0)', 'shadow_enabled = true',
                      '[node name="Backdrop" type="MeshInstance3D" parent="."]',
                      'mesh = SubResource("Mesh")', 'scale = Vector3(21, 12, 0.2)', 'position = Vector3(0, 0, -0.65)']
    if particles:
        lines += ['[node name="Particles" type="GPUParticles' + ('2D' if flat else '3D') + '" parent="."]',
                  'amount = 2048', 'preprocess = 1.0', 'use_fixed_seed = true', 'seed = 42',
                  'process_material = SubResource("Dust")']
        if flat:
            lines.append('visibility_rect = Rect2(-400, -300, 800, 600)')
        else:
            lines += ['position = Vector3(0, 0, 1)', 'visibility_aabb = AABB(-8, -5, -2, 16, 10, 4)',
                      'draw_pass_1 = SubResource("ParticleMesh")']
    return "\n".join(lines) + "\n"


def run(job, lang, driver, sync, cases):
    exe, project, env, version = job
    mode = "forward_plus" if driver == "vulkan" else "gl_compatibility"
    command = [exe, "--path", project, "--rendering-method", mode, "--rendering-driver", driver,
               "--resolution", "640x360", "--quit-after", "800", "--script",
               "res://" + ("render_matrix.gd" if lang == "gd" else "RenderMatrix.cs")]
    if not sync:
        command.append("--disable-vsync")
    result = subprocess.run(command + ["--", *cases], stdout=subprocess.PIPE, stderr=subprocess.STDOUT,
                            text=True, encoding="utf8", errors="replace", env=env, timeout=100)
    output = result.stdout
    if result.returncode or "ERROR:" in output or "MATRIX_RENDER_OK" not in output:
        raise RuntimeError(output[:1000] + output[-500:])
    meta = next(l for l in output.splitlines() if l.startswith("DRIVER ")).split(maxsplit=5)
    if meta[1] != driver:
        raise RuntimeError(meta)
    print(version, lang, *meta, flush=True)
    for case in cases:
        samples = [l.split()[2:] for l in output.splitlines() if l.startswith(f"SAMPLE {case} ")]
        if len(samples) != 60 or any(len(x) != 6 or float(x[-1]) <= 0 for x in samples):
            raise RuntimeError((case, samples[:2]))
        for index, sample in enumerate(samples):
            yield [version, lang, driver, sync, *meta[2:], case, index, *sample]


def main():
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument("previous", type=Path)
    cli.add_argument("current", type=Path)
    cli.add_argument("--out", type=Path, default=ROOT / "bin/ge-render-matrix.csv")
    cli.add_argument("--stages", nargs="+", choices=("base", "shader", "fx", "light", "particles"),
                     default=["base", "shader", "fx", "light", "particles"])
    args = cli.parse_args()
    scenes = [f"{dim}_{stage}" for dim in ("2d", "3d") for stage in args.stages]
    with tempfile.TemporaryDirectory(dir=ROOT / "bin") as tmp, args.out.open("w", newline="", encoding="utf8") as stream:
        writer = csv.writer(stream, lineterminator="\n")
        writer.writerow("engine language driver requested_vsync reported_vsync refresh_hz fps_cap adapter case frame prepare_us draw_us gap_us viewport_cpu_ms viewport_gpu_ms calls".split())
        jobs = []
        for i, editor in enumerate((args.previous, args.current)):
            job = prepare(editor.resolve(), Path(tmp) / str(i), files=("RenderMatrix.cs", "render_matrix.gd"))
            jobs.append(job)
            for name in scenes:
                (job[1] / (name + ".tscn")).write_text(make_scene(*name.split("_")))
            with (job[1] / "project.godot").open("a") as f:
                f.write("[display]\nwindow/size/viewport_width=640\nwindow/size/viewport_height=360\nwindow/vsync/vsync_mode=1\n")
        for sync in (0, 1):
            for driver in ("vulkan", "opengl3"):
                for lang in ("gd", "cs"):
                    for job in jobs if lang == "gd" else jobs[::-1]:
                        writer.writerows(run(job, lang, driver, sync, scenes))
                        stream.flush()


if __name__ == "__main__":
    main()
