from pathlib import Path
import unittest


class PhaseDocumentationTests(unittest.TestCase):
    @staticmethod
    def _section(text, heading, next_heading):
        start = text.index(heading)
        end = text.index(next_heading, start)
        return text[start:end]

    def test_phase_document_covers_complete_match_flow(self):
        text = Path("phase.md").read_text(encoding="utf-8")

        for heading in (
            "比赛初始化", "Start Phase", "Draw Phase", "Move Phase",
            "Main Phase", "Attack Phase", "End Phase", "换手与下一回合",
            "胜负检查", "断线重连"):
            self.assertIn(heading, text)

        for attack_step in (
            "攻击宣言", "When Attacking", "生命预选", "阻挡",
            "战斗或玩家伤害", "Impact", "Trigger Check", "Attack End"):
            self.assertIn(attack_step, text)

    def test_phase_document_records_authoritative_prompts_and_attack_rules(self):
        text = Path("phase.md").read_text(encoding="utf-8")

        for required_text in (
            "Start（整场仅一次，双方依序换手）",
            "Pay 1 AP to draw 1 extra card?",
            "Damage (2)",
            "Impact (1)",
            "Impact (3)",
            "Attack End Effect",
            "Activate this effect?",
            "AttackStep.None",
            "内部时序，不是独立玩家阶段",
        ):
            self.assertIn(required_text, text)

    def test_phase_document_preserves_authoritative_ordering_and_safety(self):
        text = Path("phase.md").read_text(encoding="utf-8")

        self.assertLess(
            text.index("### 6.2 When Attacking"),
            text.index("### 6.3 生命预选"))
        self.assertIn("未先选 `Yes` 时点击角色不能绕过确认", text)
        self.assertIn(
            "攻击方未获胜，或获胜但无有效 Impact，丢弃预选且进入 Attack End",
            text)

        attack_end = self._section(
            text, "### 6.8 Attack End 效果队列", "### 6.9")
        self.assertLess(
            attack_end.index("攻击方来源先处理"),
            attack_end.index("防守方来源"))
        self.assertIn("嵌套效果未完成前绝不继续下一个来源", attack_end)

        end_phase = self._section(text, "## 7. End Phase", "## 8.")
        self.assertIn("进入 End 时不执行结束阶段结算", end_phase)
        self.assertIn("End→对手 Draw 的 `Yes` 才依序执行", end_phase)
        self.assertIn("No` 留在 End，不执行该结算", end_phase)
        self.assertIn("激活当前玩家休息的角色与场地", end_phase)
        self.assertIn("手牌超过 8 张则建立会话", end_phase)
        self.assertIn("清除到回合结束的效果与临时修正", end_phase)
        self.assertNotIn("规则层注册的结束阶段效果", end_phase)
        self.assertNotIn("结束阶段效果会话", end_phase)
        self.assertNotIn("结束阶段效果待处理", text)

        self.assertIn("P0 End 后的 P1 Draw 因而自动正常抽牌", text)
        self.assertIn("断线重连必须从最新权威快照恢复", text)
        self.assertIn("真实生命身份、实体 ID、对手手牌和 token 映射不外泄", text)
        self.assertIn("在 Attack End 队列开始前排空", text)


if __name__ == "__main__":
    unittest.main()
