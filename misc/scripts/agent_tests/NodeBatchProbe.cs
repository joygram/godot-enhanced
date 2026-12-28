using System;
using Godot;

public partial class BatchDeletionProbe : Node2D
{
    public Node Victim;

    public override void _Notification(int what)
    {
        if (what == NotificationLocalTransformChanged && Victim != null)
        {
            var node = Victim;
            Victim = null;
            node.Free();
        }
    }
}

public partial class FrameTest
{
    private void CheckNodeBatches()
    {
        using var a = new Node2D();
        using var b = new Node3D();
        using var trigger = new BatchDeletionProbe();
        AddChild(a);
        AddChild(b);
        AddChild(trigger);
        var ids2 = new[] { a.GetInstanceId() };
        var ids3 = new[] { b.GetInstanceId() };
        var v2 = new[] { new Vector2(7, 8), Vector2.Inf };
        var v3 = new[] { new Vector3(3, 4, 7), Vector3.Inf };
        var t2 = new[] { new Transform2D(0.2f, v2[0]) };
        var t3 = new[] { new Transform3D(Basis.Identity, v3[0]) };
        NodeTransformBatch.GetPositions(ReadOnlySpan<ulong>.Empty, Span<Vector2>.Empty);
        foreach (bool global in new[] { false, true })
        {
            NodeTransformBatch.SetPositions(ids2, v2, global);
            NodeTransformBatch.SetPositions(ids3, v3, global);
            v2[0] = Vector2.Zero;
            v3[0] = Vector3.Zero;
            NodeTransformBatch.GetPositions(ids2, v2, global);
            NodeTransformBatch.GetPositions(ids3, v3, global);
            if (v2[0] != t2[0].Origin || v3[0] != t3[0].Origin || v2[1] != Vector2.Inf || v3[1] != Vector3.Inf)
                throw new Exception("Position batch mismatch");
            NodeTransformBatch.SetTransforms(ids2, t2, global);
            NodeTransformBatch.SetTransforms(ids3, t3, global);
            var read2 = new Transform2D[1];
            var read3 = new Transform3D[1];
            NodeTransformBatch.GetTransforms(ids2, read2, global);
            NodeTransformBatch.GetTransforms(ids3, read3, global);
            if (!read2[0].IsEqualApprox(t2[0]) || !read3[0].IsEqualApprox(t3[0]))
                throw new Exception("Transform batch mismatch");
        }
        try
        {
            NodeTransformBatch.SetPositions(ids3, v2);
            throw new Exception("Accepted wrong node type");
        }
        catch (InvalidOperationException) { }
        try
        {
            NodeTransformBatch.GetPositions(ids3, Span<Vector3>.Empty);
            throw new Exception("Accepted short buffer");
        }
        catch (ArgumentException) { }
        // A translation must preserve the exact basis even when a transform
        // was just assigned and rotation/scale have not been decomposed yet.
        var skewed = new Transform2D(1.25f, -0.125f, 0.75f, -2.5f, 31, 17);
        a.Transform = skewed;
        if (a.Position != skewed.Origin) throw new Exception("Stale position after transform");
        a.Position = new Vector2(-4, 5);
        if (a.Transform.X != skewed.X || a.Transform.Y != skewed.Y)
            throw new Exception("Translation changed the basis");
        a.Transform = skewed;
        NodeTransformBatch.SetPositions(ids2, v2);
        if (a.Transform.X != skewed.X || a.Transform.Y != skewed.Y || a.Transform.Origin != v2[0])
            throw new Exception("Batched translation changed the basis");
        a.Rotation = 0.3f;
        if (a.Position != v2[0] || !a.Scale.IsEqualApprox(skewed.Scale))
            throw new Exception("Lost cached scale or translation");

        var canvasIds = new[] { a.GetInstanceId(), trigger.GetInstanceId() };
        bool[] visibility = { false, true };
        CanvasItem.SetVisibleBatch(canvasIds, visibility);
        bool[] readVisible = { true, false, true };
        CanvasItem.IsVisibleBatch(canvasIds, readVisible);
        if (readVisible[0] || !readVisible[1] || !readVisible[2]) throw new Exception("Visibility transfer");
        CanvasItem.SetVisibleBatch(canvasIds, new[] { true, true });
        var colors = new[] { Colors.Red, Colors.Blue };
        CanvasItem.SetModulateBatch(canvasIds, colors);
        var readColors = new Color[2];
        CanvasItem.GetModulateBatch(canvasIds, readColors);
        if (readColors[0] != Colors.Red || readColors[1] != Colors.Blue) throw new Exception("Color transfer");
        Node.SetProcessPriorityBatch(canvasIds, new[] { -57, 101 });
        int[] priorities = new int[2];
        Node.GetProcessPriorityBatch(canvasIds, priorities);
        if (priorities[0] != -57 || priorities[1] != 101) throw new Exception("Signed property transfer");
        Node2D.SetRotationBatch(canvasIds, new[] { 0.25f, -0.5f });
        var angles = new float[2];
        Node2D.GetRotationBatch(canvasIds, angles);
        if (angles[0] != 0.25f || angles[1] != -0.5f) throw new Exception("Real property transfer");
        Node3D.SetTransformBatch(ids3, t3);
        var matrix = new Transform3D[1];
        Node3D.GetTransformBatch(ids3, matrix);
        if (!t3[0].IsEqualApprox(matrix[0])) throw new Exception("3D property transfer");
        using (var body = new CharacterBody2D())
        {
            CharacterBody2D.SetVelocityBatch(new[] { body.GetInstanceId() }, new[] { Vector2.Left });
            if (body.Velocity != Vector2.Left) throw new Exception("Velocity transfer");
            body.Free();
        }
        using (var audio = new AudioStreamPlayer())
        {
            AudioStreamPlayer.SetPitchScaleBatch(new[] { audio.GetInstanceId() }, new[] { 0.75f });
            if (audio.PitchScale != 0.75f) throw new Exception("Audio transfer");
            audio.Free();
        }
        try
        {
            CanvasItem.SetVisibleBatch(ids3, visibility);
            throw new Exception("Accepted incorrect property receiver");
        }
        catch (InvalidOperationException) { }
        try
        {
            CanvasItem.SetVisibleBatch(new[] { ids2[0], ids3[0] }, visibility);
            throw new Exception("Accepted incorrect property receiver");
        }
        catch (InvalidOperationException ex) when (ex.Message.Contains("index 1", StringComparison.Ordinal)) { }
        if (a.Visible) throw new Exception("Lost valid prefix before receiver type change");
        a.Visible = true;
        GD.Print("MONO_PROPERTY_BATCH_OK");
        trigger.SetNotifyLocalTransform(true);
        trigger.Victim = a;
        try
        {
            Node2D.SetPositionBatch(new[] { trigger.GetInstanceId(), ids2[0] },
                new[] { Vector2.One, Vector2.Zero });
            throw new Exception("Accepted a node freed by an earlier notification");
        }
        catch (InvalidOperationException ex) when (ex.Message.Contains("index 1", StringComparison.Ordinal)) { }
        if (trigger.Position != Vector2.One || IsInstanceValid(a)) throw new Exception("Batch lifetime failure");
        trigger.Free();
        b.Free();
        GD.Print("MONO_NODE_BATCH_OK");
    }

    private static void CompareNodeBatches(Node2D gd)
    {
        const int count = 1024, passes = 20;
        using var method = new StringName("measure_nodes");
        foreach (bool spatial in new[] { false, true })
        {
            var two = new Node2D[count];
            var three = new Node3D[count];
            var ids = new ulong[count];
            var src2 = new Vector2[count];
            var src3 = new Vector3[count];
            var dst2 = new Vector2[count];
            var dst3 = new Vector3[count];
            for (int i = 0; i < count; i++)
            {
                if (spatial) ids[i] = (three[i] = new Node3D()).GetInstanceId();
                else ids[i] = (two[i] = new Node2D()).GetInstanceId();
                src2[i] = new Vector2(i, -i);
                src3[i] = new Vector3(i, -i, i + 1);
            }
            try
            {
                for (int round = -3; round < 12; round++)
                for (int step = 0; step < 3; step++)
                {
                    int route = (round + 3 + step) % 3;
                    long elapsed, allocated = 0;
                    if (route == 0)
                    {
                        using var result = gd.Call(method, spatial, count, passes);
                        elapsed = result.AsInt64();
                        if (elapsed <= 0) throw new Exception("GD batch mismatch");
                    }
                    else
                    {
                        long before = GC.GetAllocatedBytesForCurrentThread();
                        ulong start = Time.GetTicksUsec();
                        for (int pass = 0; pass < passes; pass++)
                        {
                            if (spatial)
                            {
                                if (route == 1)
                                {
                                    for (int i = 0; i < count; i++) three[i].Position = src3[i];
                                    for (int i = 0; i < count; i++) dst3[i] = three[i].Position;
                                }
                                else
                                {
                                    NodeTransformBatch.SetPositions(ids, src3);
                                    NodeTransformBatch.GetPositions(ids, dst3);
                                }
                            }
                            else if (route == 1)
                            {
                                for (int i = 0; i < count; i++) two[i].Position = src2[i];
                                for (int i = 0; i < count; i++) dst2[i] = two[i].Position;
                            }
                            else
                            {
                                NodeTransformBatch.SetPositions(ids, src2);
                                NodeTransformBatch.GetPositions(ids, dst2);
                            }
                        }
                        elapsed = (long)(Time.GetTicksUsec() - start);
                        allocated = GC.GetAllocatedBytesForCurrentThread() - before;
                        for (int i = 0; i < count; i++)
                            if (spatial ? src3[i] != dst3[i] : src2[i] != dst2[i])
                                throw new Exception("C# batch mismatch");
                    }
                    if (round >= 0) GD.Print($"NODE_BATCH {(spatial ? 3 : 2)} {route} {round} {elapsed} {allocated}");
                }
            }
            finally
            {
                foreach (Node node in spatial ? (Node[])three : two) node.Free();
            }
        }
    }
}
