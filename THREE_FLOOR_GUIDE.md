# 三层咖啡馆小组协作说明

Unity 6000.3.1f1 / URP。用 Unity Hub 打开本项目根目录，等待资源导入。

## 打开与分工

| 成员 | 工作场景 | 负责的 Prefab |
| --- | --- | --- |
| A（一楼） | `Assets/ThreeFloorCafe/Floor1/Floor1_Work.unity` | `Assets/ThreeFloorCafe/Floor1/Floor1.prefab` |
| B（二楼） | `Assets/ThreeFloorCafe/Floor2/Floor2_Work.unity` | `Assets/ThreeFloorCafe/Floor2/Floor2.prefab` |
| C（三楼） | `Assets/ThreeFloorCafe/Floor3/Floor3_Work.unity` | `Assets/ThreeFloorCafe/Floor3/Floor3.prefab` |

整合场景：`Assets/Scenes/MainScene.unity`。场景直接引用三个楼层 Prefab 和共用楼梯 Prefab；修改并保存楼层 Prefab 后，整合场景会自动体现修改。

## 尺寸与坐标

- 每层楼板为 8×6 米，墙厚 0.2 米，净高 3 米，层间距 3.2 米。
- 一楼、二楼、三楼地面标高分别为 Y=0、3.2、6.4 米。
- 每个楼层 Prefab 的局部地面标高均为 Y=0；工作场景保留该层真实世界标高。不要移动或缩放楼层根对象。
- 共用双跑楼梯位于右侧，楼梯间约 3.2×6 米。踏步宽 1.2 米、深 0.36 米、高 0.16 米，每层 20 级。
- 一楼正门在前方（Z=-3），楼梯入口位于每层右前方（X=4，Z≈-2.45）。保持门口和楼梯通道畅通。
- 一楼为大厅和吧台，二楼为限时用餐区，三楼为咖啡工坊。前侧和左侧的玻璃窗带碰撞体。

## 每位成员的操作

1. 拉取最新 `main`，建立自己的工作分支后打开自己负责的工作场景。
2. 在 Project 中双击自己的 `FloorN.prefab`，进入 Prefab Mode。
3. 在 `Decorate_This_Floor` 下添加本层家具和装饰，保存 Prefab。若直接在工作场景修改 Prefab 实例，必须用 Overrides → Apply 将改动应用到自己的 Prefab；仅保存工作场景不会更新整合场景。
4. 将本层新增材质、模型和贴图放在自己的 `FloorN` 文件夹中。
5. 打开 `MainScene` 检查整合效果。只提交自己楼层的文件和对应 `.meta`，不要各自修改整合场景或共用楼梯。

共用建筑位于 `Assets/ThreeFloorCafe/Shared`，交给一名整合负责人维护。使用独立分支协作，提交前先拉取最新修改。不要提交 Library、Temp、Logs 或录屏。

## 预览与检查

`Preview/ThreeFloor_Exterior.png`：整栋建筑外观。

`Preview/ThreeFloor_Cutaway.png`：暂时隐藏前墙、左墙和屋顶的剖视预览；实际场景仍保留这些构件。

`Preview/validation.txt` 记录初始建筑结构检查。整合版的第三人称操作和各楼层试玩步骤见 [README](README.md)。

`Assets/Editor/ThreeFloorBuilder.cs` 为初次建模脚本。**开始小组装修后不要再次运行 CozyCafe → Build Three Floor Empty Rooms**：该命令会重新生成并覆盖楼层 Prefab、工作场景和整合场景。

作业若要求制作过程录屏，各成员仍需在自己制作时录屏；Git 提交记录不能代替录屏。
