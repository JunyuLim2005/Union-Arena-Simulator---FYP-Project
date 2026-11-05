
## 正式审查补充：错误输入必须产生本次新反馈

正式 Task 8 review 发现一项 Important：旧 `Wrong()` 仅检查当前可见 feedback label，前一步真实遮罩点击已可能留下同样的 `Follow the highlighted step.`；如果本次错误 adapter action 静默返回，旧文字仍可令断言通过。这是验收覆盖缺口，不能沿用此前绿色结果。

仅修改 `Assets/Tests/PlayMode/UATutorialFullFlowTests.cs`：`Wrong` 改为 coroutine，每次 action 前临时订阅公开 `host.FeedbackRequested`，只记录本次订阅期间的事件 count/text；执行 action 并观察一个 Unity frame后，要求恰好 **1** 个新事件、事件文本精确为 `Follow the highlighted step.`。同时保留可见 label、revision 不变和 Recovery 关闭的断言。订阅在 `try/finally` 中无条件取消，四个 caller 都 `yield return Wrong(...)`；既有 Life modal 前的 render frame并入该观察帧，没有任意 sleep。前面的遮罩点击不在本次订阅窗口内，不能计入新事件。

新的 fresh 保护清单 `tmp/task8-feedback-protected-backup/manifest.json` 共 **3,789 个规范化且不重复路径**，以本次 follow-up 开始时的当前字节保存原有 workflow/report/tmp/受保护资产。runner只使用新的 `task8-feedback-*` 入口和输出，不使用旧 finally 清单，不覆盖旧报告和证据。仅在所有 runner finally 完成后有意追加本报告。

原生 Windows PowerShell命令：

```powershell
& 'C:\WINDOWS\System32\WindowsPowerShell\v1.0\powershell.exe' -NoProfile -ExecutionPolicy Bypass -File '.\tmp\task8-feedback-bounded-tests.ps1' -Platform PlayMode -AssemblyNames FYP.UA.Networking.Tests -TestFilter 'FYP.UA.Networking.Tests.UATutorialFullFlowTests' -Phase feedback-focused-green -TimeoutSeconds 300
& 'C:\WINDOWS\System32\WindowsPowerShell\v1.0\powershell.exe' -NoProfile -ExecutionPolicy Bypass -File '.\tmp\task8-feedback-bounded-tests.ps1' -Platform PlayMode -AssemblyNames FYP.UA.Networking.Tests -Phase feedback-full-green -TimeoutSeconds 600
```

Focused：`tmp/task8-feedback-focused-green-PlayMode.xml` **3 total / 3 passed / 0 failed / 0 skipped**，duration27.4969013秒；native exit0、VERIFIED_EXIT_CODE0、PROTECTED_RESTORE=SHA256_MATCH。新的 exact test source SHA256另存 `tmp/task8-feedback-reviewed-source-hash.json`。

最终完整XML、正式复审结论、保护审计和follow-up commit：待本轮结束后填写。
