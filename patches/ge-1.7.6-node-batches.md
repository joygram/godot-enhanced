# GE 1.7.6 node batches on Mono Web

Engine 4892367277 · SDK 4.8.0-ge.1.7.6 · [432 samples](ge-1.7.6-node-batches.csv) · [single-node comparison](ge-1.7.4-node.md)

## What changed

Moving a Node2D now updates its translation column without recomputing rotation, scale or skew. Reading Position uses the translation column directly. This applies to GD and C# without project changes. Rotation and scale still trigger lazy decomposition when needed. The tests check exact preservation of a reflected, skewed basis and verify that a later rotation preserves scale. Existing Node3D properties keep their single-call behavior.

The optional C# NodeTransformBatch API moves the loop across the native boundary. One SetPositions and one GetPositions call per pass replace 2,048 individual property calls for 1,024 nodes. The C++ loop resolves each instance ID immediately before accessing the node and calls its normal methods. This preserves notifications and handles nodes removed by earlier callbacks. No raw node pointers survive the call. There is no automatic buffering of individual property writes.

## Results

| Template | Nodes | GD ms | C# individual ms | C# batch ms | Speedup vs individual | Speedup vs GD | Batch managed B median / max |
|---|---|---:|---:|---:|---:|---:|---:|
| ST | 2D | 2.6100 | 2.4450 | 0.2500 | 9.78× | 10.44× | 0 / 0 |
| ST | 3D | 2.4300 | 2.2575 | 0.1350 | 16.72× | 18.00× | 0 / 344 |
| MT | 2D | 2.5925 | 3.4195 | 0.5075 | 6.74× | 5.11× | 0 / 0 |
| MT | 3D | 1.8860 | 3.2575 | 0.3950 | 8.25× | 4.77× | 0 / 344 |

Each timed sample writes 1,024 positions and then reads all 1,024 positions, repeated 20 times with fixed inputs. C# makes 40,960 individual calls or 40 batch calls. Both C# paths use the same nodes, source values and reusable destination buffers. Typed GDScript uses equivalent typed node arrays and packed vector arrays. Nodes are detached. The GD fixture creates nodes before each sample and releases them after it. C# reuses its nodes for all rounds. Setup, ID capture, result checks and cleanup are outside the timer. The fixture validates output coordinates after each sample.

Each template ran three fresh Chrome sessions with three warmups and 12 measured rounds per session. The order rotates between GD, C# individual and C# batch. Times are medians of 36 samples. Ratios divide median times. ST and MT indicate Release template support. All node operations execute on the main thread. Managed bytes come from GC.GetAllocatedBytesForCurrentThread for the C# interval. GD has no equivalent reading here. This measures transfer of positions, with no physics simulation, rendering throughput, real scene hierarchy or gameplay logic. It cannot predict whole-game FPS. Do not compare these times directly with the earlier single-node test, which reads immediately after every write.

## Individual property control

The same sessions also ran the [single-node control](ge-1.7.6-scalar.csv). Here each of 20,000 writes changes the position and is immediately followed by a read of the same node. Each median uses 30 samples. This path does not use NodeTransformBatch.

| Template | Node | GD ms | C# property ms |
|---|---|---:|---:|
| ST | Node2D | 1.5275 | 2.2450 |
| ST | Node3D | 1.5775 | 2.1750 |
| MT | Node2D | 1.4625 | 2.9965 |
| MT | Node3D | 1.6750 | 2.9290 |

## Use from C#

Cache IDs and allocate the buffers when the node set changes. Update on the main thread. If gameplay already computes the positions, only the write is needed.

```csharp
using Godot;

public sealed class Crowd
{
    private readonly ulong[] ids;
    private readonly Vector2[] positions;

    public Crowd(Node2D[] nodes)
    {
        ids = new ulong[nodes.Length];
        positions = new Vector2[nodes.Length];
        for (int i = 0; i < nodes.Length; i++)
            ids[i] = nodes[i].GetInstanceId();
    }

    public void Move(Vector2 offset)
    {
        NodeTransformBatch.GetPositions(ids, positions);
        for (int i = 0; i < positions.Length; i++)
            positions[i] += offset;
        NodeTransformBatch.SetPositions(ids, positions);
    }
}
```

Use Vector3 with Node3D IDs. GetTransforms and SetTransforms accept Transform2D or Transform3D buffers. Pass global: true for in-tree global coordinates. The default is local space. Do not mutate the buffers during callbacks. Empty inputs are a no-op. A short buffer fails before touching the scene. Stale, wrong-type or inaccessible nodes stop processing at the reported index. Earlier writes remain in effect. Refresh IDs after replacing nodes. Keep individual calls when the next operation needs the immediately preceding write or when callback order would change.

## Reproduce

Build the two matching Release templates. Use [the fixture instructions](ge-1.7-web.md#reproduction) with version 4.8.0-ge.1.7.6 and hash 4892367277. Save the output of each successful check_mono_frame.py run under bin/matrix as t176-st-1.log through t176-st-3.log and t176-mt-1.log through t176-mt-3.log. Then run:

```sh
python misc/scripts/report_node_batches.py bin/matrix t176 patches/ge-1.7.6-node-batches.csv
```

The fixture also exercises local and global transform and position round trips, empty and short spans, mismatched node types, sentinel elements, exact basis preservation, and deletion of the next node inside a synchronous transform notification. The API uses 245 runtime callbacks. Both templates rejected the previous GE package during the compatibility test.
