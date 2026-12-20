namespace SpireAdvisor.Forestcraft.Policy;

internal sealed partial class RunePolicy
{
    // Fixed inference schema. Nothing in a weight file can choose the operations to run.
    private void ReadLayers(Weights weights)
    {
        void LinearLayer(string key, int input, int output, bool bias = true) =>
            _layers.Add(key, (new Dense(weights, key, input, output, bias: bias), input, output));
        void NormLayer(string key, int size) =>
            _norms.Add(key, (new LayerNorm(weights, key, size), size));
        void ScoreLayer(string key, int input, int heads, bool bias = false) =>
            _scores.Add(key, (weights.Take(key + ".weight", heads, input),
                bias ? weights.Take(key + ".bias", heads) : new float[heads], input));
        void Transformer(string prefix, int width, int ff)
        {
            LinearLayer(prefix + ".qkv", width, 3 * width);
            LinearLayer(prefix + ".proj", width, width);
            LinearLayer(prefix + ".ff1", width, ff);
            LinearLayer(prefix + ".ff2", ff, width);
            LinearLayer(prefix + ".film", width, 4 * width);
        }

        Transformer("blocks.0", 64, 192);
        Transformer("blocks.1", 64, 192);
        Transformer("alternatives.compare", 64, 128);
        Transformer("joint.blocks.0", 128, 384);
        Transformer("joint.blocks.1", 128, 384);
        LinearLayer("act_ctx", 64, 64, false);
        LinearLayer("act_refs", 128, 64, false);
        LinearLayer("act_score.1.0", 64, 64);
        ScoreLayer("act_score.1.2", 64, 1, true);
        LinearLayer("action_interactions", 16, 64, false);
        NormLayer("alternatives.condition.0", 128);
        LinearLayer("alternatives.condition.1", 128, 64);
        LinearLayer("alternatives.immediate", 100, 64, false);
        NormLayer("alternatives.norm", 64);
        NormLayer("alternatives.project.0", 192);
        LinearLayer("alternatives.project.1", 192, 64, false);
        ScoreLayer("alternatives.score", 64, 1);
        LinearLayer("candidate", 20, 64);
        LinearLayer("card_traits", 16, 64, false);
        LinearLayer("child", 64, 64, false);
        LinearLayer("condition", 22, 64);
        NormLayer("effects.action.0", 192);
        LinearLayer("effects.action.1", 192, 96);
        LinearLayer("effects.amounts", 96, 96, false);
        NormLayer("effects.board.0", 128);
        LinearLayer("effects.board.1", 128, 96);
        NormLayer("effects.context", 96);
        LinearLayer("effects.cross.0", 288, 192);
        LinearLayer("effects.cross.2", 192, 96);
        NormLayer("effects.cross.3", 96);
        LinearLayer("effects.entity", 192, 64, false);
        NormLayer("effects.norm", 96);
        LinearLayer("effects.piles", 768, 96, false);
        LinearLayer("effects.prints", 960, 96, false);
        ScoreLayer("effects.score", 96, 4);
        NormLayer("encounter.action_norm", 64);
        LinearLayer("encounter.effects", 112, 64, false);
        LinearLayer("encounter.mix.0", 192, 128);
        LinearLayer("encounter.mix.2", 128, 64);
        NormLayer("encounter.norm", 64);
        NormLayer("encounter.play.0", 192);
        LinearLayer("encounter.play.1", 192, 64, false);
        ScoreLayer("encounter.score", 64, 2);
        NormLayer("encounter.situation.0", 640);
        LinearLayer("encounter.situation.1", 640, 128);
        LinearLayer("encounter.situation.3", 128, 128);
        LinearLayer("joint.amounts", 100, 128, false);
        NormLayer("joint.condition.0", 184);
        LinearLayer("joint.condition.1", 184, 128);
        NormLayer("joint.condition.2", 128);
        NormLayer("joint.entity.0", 192);
        LinearLayer("joint.entity.1", 192, 128);
        NormLayer("joint.norm", 128);
        NormLayer("joint.options.0", 320);
        LinearLayer("joint.options.1", 320, 128);
        ScoreLayer("joint.score", 128, 2);
        LinearLayer("joint.visible", 30, 128, false);
        NormLayer("loadout.choice.0", 192);
        LinearLayer("loadout.choice.1", 192, 64, false);
        NormLayer("loadout.interact.0", 192);
        LinearLayer("loadout.interact.1", 192, 128);
        LinearLayer("loadout.interact.3", 128, 64);
        NormLayer("loadout.norm", 64);
        NormLayer("loadout.piece.0", 64);
        LinearLayer("loadout.piece.1", 64, 64, false);
        NormLayer("loadout.plan.0", 448);
        LinearLayer("loadout.plan.1", 448, 64);
        LinearLayer("loadout.plan.3", 64, 64);
        LinearLayer("loadout.quantities", 112, 64, false);
        ScoreLayer("loadout.score", 64, 4);
        LinearLayer("numbers", 30, 64);
        NormLayer("out_norm", 64);
        NormLayer("panel.condition.0", 64);
        LinearLayer("panel.condition.1", 64, 128);
        LinearLayer("panel.merge.0", 192, 64);
        NormLayer("panel.merge.2", 64);
        NormLayer("panel.norm", 64);
        LinearLayer("panel.numbers", 96, 64);
        NormLayer("panel.play.0", 320);
        LinearLayer("panel.play.1", 320, 64, false);
        LinearLayer("panel.public", 69, 64);
        ScoreLayer("panel.score", 64, 2);
        NormLayer("panel.state.0", 896);
        LinearLayer("panel.state.1", 896, 64, false);
        NormLayer("relations.condition.0", 128);
        LinearLayer("relations.condition.1", 128, 64);
        NormLayer("relations.input_norm", 64);
        LinearLayer("relations.key_value", 128, 128, false);
        NormLayer("relations.norm", 64);
        LinearLayer("relations.numbers", 40, 64, false);
        LinearLayer("relations.play", 320, 64, false);
        LinearLayer("relations.project", 64, 64);
        NormLayer("relations.query_norm", 64);
        NormLayer("relations.read.0", 256);
        LinearLayer("relations.read.1", 256, 128);
        LinearLayer("relations.read.3", 128, 64);
        ScoreLayer("relations.score", 64, 2);
    }
}
