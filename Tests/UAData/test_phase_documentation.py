from pathlib import Path
import unittest


class PhaseDocumentationTests(unittest.TestCase):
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


if __name__ == "__main__":
    unittest.main()
