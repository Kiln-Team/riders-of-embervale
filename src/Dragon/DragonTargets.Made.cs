// SPDX-License-Identifier: MIT
// Made by art/dragon/targets.py: change it there.
namespace WarHorse;

internal static partial class DragonTargets
{
    internal static readonly LimbTarget[] All =
    [
        new("Head", "head", new("105641e1-37a8-5c57-8b3d-6378b9c66382"), DragonLimb.Head, 2.5, [(new(-0.4125f, 0.0375f, 0), new(1.3125f, 0.45f, 0.4875f)), (new(0.675f, 0.3f, 0), new(0.6375f, 0.45f, 0.45f))]),
        new("Generic02", "neck_011", new("1d85c8a0-95fe-5c96-b918-30009f735cbe"), DragonLimb.Neck, 2, [(new(0.075f, 0.1125f, 0), new(0.675f, 0.6f, 0.375f))]),
        new("Generic03", "neck_008", new("a3d6debd-312e-5283-b7a9-74ca2b6feb72"), DragonLimb.Neck, 1, [(new(0.15f, 0.0375f, 0), new(0.675f, 0.675f, 0.465f))]),
        new("Generic00", "neck_005", new("ac0ad43f-85ee-5ab7-a88c-ffca55e6e026"), DragonLimb.Neck, 1, [(new(0.075f, -0.0375f, 0), new(0.675f, 0.825f, 0.6375f))]),
        new("Generic04", "neck_002", new("36def00b-29ae-571d-bce3-099ed612a32e"), DragonLimb.Neck, 1, [(new(0.3075f, -0.195f, 0), new(1.0725f, 0.915f, 0.72f))]),
        new("Chest", "spine_004", new("8a154506-669e-532c-b795-db3db4559b16"), DragonLimb.Breast, 1, [(new(-0.54f, -0.465f, 0), new(0.69f, 1.17f, 1.23f)), (new(0.2325f, 0.225f, 0), new(1.7475f, 0.795f, 0.2025f))]),
        new("Pelvis", "pelvis", new("79bf4006-19f4-5014-8635-ba69962ea82b"), DragonLimb.Belly, 1, [(new(-2.2575f, 0.0075f, 0), new(1.53f, 0.8775f, 0.9225f)), (new(-2.34f, 0.18f, 0), new(0.7725f, 0.54f, 1.9425f)), (new(-0.45f, 0.2625f, 2.175f), new(1.65f, 0.3f, 1.5f)), (new(-0.45f, 0.2625f, -2.175f), new(1.65f, 0.3f, 1.5f))]),
        new("KneeL", "thigh_L", new("c512899b-3fa2-5e80-b134-cc33f13af436"), DragonLimb.Leg, 1, [(new(-0.3675f, 0.0375f, 0), new(0.2325f, 0.435f, 0.6075f)), (new(-0.3825f, 0.3675f, -0.1575f), new(0.4875f, 0.3975f, 0.09f))]),
        new("KneeR", "thigh_R", new("e881dc56-6435-5367-bdbb-9ba089859af2"), DragonLimb.Leg, 1, [(new(-0.3675f, 0.0375f, 0), new(0.2325f, 0.435f, 0.6075f)), (new(-0.3825f, 0.3675f, 0.1575f), new(0.4875f, 0.3975f, 0.09f))]),
        new("FootL", "lower_leg_L", new("e8694fbd-da03-58fd-8cb1-9fcdad273f5c"), DragonLimb.Leg, 1, [(new(-0.2175f, -0.1575f, 0), new(0.6375f, 0.435f, 0.375f)), (new(-0.9525f, 0.615f, 0.1875f), new(0.4425f, 0.765f, 0.465f)), (new(-1.665f, 0.2925f, -0.015f), new(0.2775f, 0.18f, 0.3075f))]),
        new("FootR", "lower_leg_R", new("a5a0544d-4be7-5965-a7f8-8d9023323a79"), DragonLimb.Leg, 1, [(new(-0.2175f, -0.1575f, 0), new(0.6375f, 0.435f, 0.375f)), (new(-0.9525f, 0.615f, -0.1875f), new(0.4425f, 0.765f, 0.465f)), (new(-1.665f, 0.2925f, 0.015f), new(0.2775f, 0.18f, 0.3075f))]),
        new("Generic05", "tail_002", new("86c64caa-6720-5776-8786-a542bc3c0180"), DragonLimb.Tail, 1, [(new(0.4275f, 0.045f, 0), new(1.335f, 0.525f, 0.6525f)), (new(-0.1725f, 0.765f, 0), new(1.6575f, 0.3375f, 0.1875f))]),
        new("Generic06", "tail_005", new("73f7fc89-522c-5465-b7a4-b29e66bd3ccd"), DragonLimb.Tail, 1, [(new(-0.1125f, 0.075f, 0), new(0.7425f, 0.4425f, 0.4125f))]),
        new("Generic07", "tail_008", new("2b47f85d-1ad7-5765-93bf-ba6cc3abd534"), DragonLimb.Tail, 1, [(new(-0.3f, 0.075f, 0), new(0.9f, 0.375f, 0.315f))]),
        new("Generic08", "tail_011", new("74a0b8cf-27ef-5a89-9e44-83b0fd1681cc"), DragonLimb.Tail, 1, [(new(-0.3f, 0.075f, 0), new(0.9f, 0.315f, 0.2625f))]),
        new("Generic09", "tail_015", new("fb662c18-ae53-5578-8784-97b63e1543d9"), DragonLimb.Tail, 1, [(new(-0.45f, 0, 0), new(1.35f, 0.225f, 0.75f))]),
        new("ArmL", "wing_arm_L", new("bc397bf8-9d00-55a1-90c8-937968ba7564"), DragonLimb.Arm, 1, [(new(-1.2f, 0.075f, -0.075f), new(1.275f, 0.375f, 0.45f))]),
        new("Block", "wing_arm_R", new("2d49654d-1e9b-5a19-b8fc-3e0ac5c0201e"), DragonLimb.Arm, 1, [(new(-1.2f, 0.075f, 0.075f), new(1.275f, 0.375f, 0.45f))]),
        new("HandL", "wing_forearm_L", new("9a502cfc-e96a-59e2-af57-7a4ccb6bb25c"), DragonLimb.Arm, 1, [(new(-1.65f, 0.06f, 0.15f), new(1.725f, 0.3f, 0.4125f))]),
        new("HandR", "wing_forearm_R", new("0425623e-1ab4-510d-a5bf-fb00022918a8"), DragonLimb.Arm, 1, [(new(-1.65f, 0.06f, -0.15f), new(1.725f, 0.3f, 0.4125f))]),
        new("FootRL", "wing_finger1_2_L", new("c096527d-9198-517c-8c8c-a2a3db1de469"), DragonLimb.Wing, 0.8, [(new(2.8875f, 0, -0.075f), new(1.0125f, 0.225f, 0.3f)), (new(0.9375f, 0, -0.2625f), new(0.9375f, 0.225f, 0.4875f)), (new(-0.8625f, 0, -0.4125f), new(0.8625f, 0.225f, 0.6375f)), (new(-2.625f, 0, -0.6375f), new(0.9f, 0.225f, 0.8625f))]),
        new("FootRR", "wing_finger1_2_R", new("1094c5a1-2fe0-586a-affe-615d0a3cf62a"), DragonLimb.Wing, 0.8, [(new(2.8875f, 0, 0.075f), new(1.0125f, 0.225f, 0.3f)), (new(0.9375f, 0, 0.2625f), new(0.9375f, 0.225f, 0.4875f)), (new(-0.8625f, 0, 0.4125f), new(0.8625f, 0.225f, 0.6375f)), (new(-2.625f, 0, 0.6375f), new(0.9f, 0.225f, 0.8625f))]),
        new("HandPalmL", "wing_finger1_3_L", new("237dda68-f07f-5093-91a9-d2dbad02597e"), DragonLimb.Wing, 0.8, [(new(-0.7875f, 0, -0.75f), new(0.7875f, 0.225f, 0.975f)), (new(-2.3625f, 0, -0.8625f), new(0.7875f, 0.225f, 1.0875f)), (new(-4.5f, 0, -0.9375f), new(1.35f, 0.225f, 1.1625f))]),
        new("HandPalmR", "wing_finger1_3_R", new("f967cb83-939d-51ff-9e69-3ddadd300c53"), DragonLimb.Wing, 0.8, [(new(-0.7875f, 0, 0.75f), new(0.7875f, 0.225f, 0.975f)), (new(-2.3625f, 0, 0.8625f), new(0.7875f, 0.225f, 1.0875f)), (new(-4.5f, 0, 0.9375f), new(1.35f, 0.225f, 1.1625f))]),
        new("Generic10", "wing_finger2_2_L", new("de88f136-aa1b-5224-ab0d-6f5a82609cd2"), DragonLimb.Wing, 0.8, [(new(2.5875f, 0, -0.075f), new(0.8625f, 0.225f, 0.3f)), (new(0.8625f, 0, -0.2625f), new(0.8625f, 0.225f, 0.4875f)), (new(-0.75f, 0, -0.4125f), new(0.75f, 0.225f, 0.6375f)), (new(-2.2875f, 0, -0.5625f), new(0.7875f, 0.225f, 0.7875f))]),
        new("Generic11", "wing_finger2_2_R", new("982510ff-1c4f-50e0-b91f-b71b09424009"), DragonLimb.Wing, 0.8, [(new(2.5875f, 0, 0.075f), new(0.8625f, 0.225f, 0.3f)), (new(0.8625f, 0, 0.2625f), new(0.8625f, 0.225f, 0.4875f)), (new(-0.75f, 0, 0.4125f), new(0.75f, 0.225f, 0.6375f)), (new(-2.2875f, 0, 0.5625f), new(0.7875f, 0.225f, 0.7875f))]),
        new("Generic12", "wing_finger2_3_L", new("70ff4d09-1c81-53d7-b950-b598c7deb4c7"), DragonLimb.Wing, 0.8, [(new(-0.675f, 0, -0.7125f), new(0.675f, 0.225f, 0.9375f)), (new(-2.0625f, 0, -0.7875f), new(0.7125f, 0.225f, 1.0125f)), (new(-4.0125f, 0, -0.7875f), new(1.2375f, 0.225f, 1.0125f))]),
        new("Generic13", "wing_finger2_3_R", new("09a5813e-4c8f-574e-84f6-d167e5428055"), DragonLimb.Wing, 0.8, [(new(-0.675f, 0, 0.7125f), new(0.675f, 0.225f, 0.9375f)), (new(-2.0625f, 0, 0.7875f), new(0.7125f, 0.225f, 1.0125f)), (new(-4.0125f, 0, 0.7875f), new(1.2375f, 0.225f, 1.0125f))]),
        new("Generic14", "wing_finger3_2_L", new("371b4c10-5be2-57bb-883f-a6d3c001318a"), DragonLimb.Wing, 0.8, [(new(2.1375f, 0, -0.075f), new(0.7125f, 0.225f, 0.3f)), (new(0.7125f, 0, -0.2625f), new(0.7125f, 0.225f, 0.4875f)), (new(-0.6375f, 0, -0.4125f), new(0.6375f, 0.225f, 0.6375f)), (new(-1.9125f, 0, -0.5625f), new(0.6375f, 0.225f, 0.7875f))]),
        new("Generic15", "wing_finger3_2_R", new("3fd3123b-03be-5e38-b0d2-5758371e14a7"), DragonLimb.Wing, 0.8, [(new(2.1375f, 0, 0.075f), new(0.7125f, 0.225f, 0.3f)), (new(0.7125f, 0, 0.2625f), new(0.7125f, 0.225f, 0.4875f)), (new(-0.6375f, 0, 0.4125f), new(0.6375f, 0.225f, 0.6375f)), (new(-1.9125f, 0, 0.5625f), new(0.6375f, 0.225f, 0.7875f))]),
        new("Generic16", "wing_finger3_3_L", new("b71c50b9-1433-56be-8b48-b9cbe4e200d7"), DragonLimb.Wing, 0.8, [(new(-0.5625f, 0, -0.6375f), new(0.5625f, 0.225f, 0.8625f)), (new(-1.6875f, 0, -0.6375f), new(0.5625f, 0.225f, 0.8625f)), (new(-3.15f, 0, -0.4125f), new(0.9f, 0.225f, 0.6375f))]),
        new("Generic17", "wing_finger3_3_R", new("9ac22f4c-7f35-5e1b-b928-33bfd425dc9b"), DragonLimb.Wing, 0.8, [(new(-0.5625f, 0, 0.6375f), new(0.5625f, 0.225f, 0.8625f)), (new(-1.6875f, 0, 0.6375f), new(0.5625f, 0.225f, 0.8625f)), (new(-3.15f, 0, 0.4125f), new(0.9f, 0.225f, 0.6375f))]),
        new("Generic18", "wing_finger4_2_L", new("23ca6ebc-4055-54f0-a2e0-abcc64548466"), DragonLimb.Wing, 0.8, [(new(1.5f, 0, -0.6375f), new(0.6f, 0.225f, 0.8625f)), (new(0.2625f, 0, -1.1625f), new(0.6375f, 0.225f, 1.3875f)), (new(-1.125f, 0, -1.5375f), new(0.75f, 0.225f, 1.7625f)), (new(-2.8125f, 0, -1.8375f), new(0.9375f, 0.225f, 2.0625f))]),
        new("Generic19", "wing_finger4_2_R", new("04c34cba-a2a9-5889-b7f4-1ba6383a6659"), DragonLimb.Wing, 0.8, [(new(1.5f, 0, 0.6375f), new(0.6f, 0.225f, 0.8625f)), (new(0.2625f, 0, 1.1625f), new(0.6375f, 0.225f, 1.3875f)), (new(-1.125f, 0, 1.5375f), new(0.75f, 0.225f, 1.7625f)), (new(-2.8125f, 0, 1.8375f), new(0.9375f, 0.225f, 2.0625f))]),
    ];
}
