using System.Collections.Generic;
using System.Linq;

namespace OpTicX.Engine.Power
{
    // Values for the two plans of the Power page that also set policies the notes leave alone.
    // Every number is only written when this PC lists it or has it inside its range.
    public static class PowerPlans
    {
        public const string Balance = "equilibrio", Ultra = "ultra";

        const string IdleDisable = "5d76a2ca-e8c0-402f-a133-2158492d58ad";

        class Pair { public uint Ac, Dc; public Pair(uint ac, uint dc) { Ac = ac; Dc = dc; } }

        // «OpTicX Equilibrio»: turbo when it is needed, rest when it isn't. Plugged in and on battery.
        static readonly Dictionary<string, Pair> BalanceValues = new Dictionary<string, Pair>
        {
            ["893dee8e-2bef-41e0-89c6-b55d0929964c"] = new Pair(5, 5),     // minimum processor state
            ["893dee8e-2bef-41e0-89c6-b55d0929964d"] = new Pair(5, 5),
            ["893dee8e-2bef-41e0-89c6-b55d0929964e"] = new Pair(5, 5),
            ["bc5038f7-23e0-4960-96da-33abaf5935ee"] = new Pair(100, 100),
            ["bc5038f7-23e0-4960-96da-33abaf5935ec"] = new Pair(100, 100), // maximum: never capped, so games keep the turbo
            ["bc5038f7-23e0-4960-96da-33abaf5935ed"] = new Pair(100, 100),
            ["be337238-0d82-4146-a960-4f3749d470c7"] = new Pair(4, 3),     // turbo: efficient aggressive / efficient
            ["36687f9e-e3a5-4dbf-b1dc-15eb381c6863"] = new Pair(25, 60),   // energy preference: 0 = speed, 100 = saving
            ["36687f9e-e3a5-4dbf-b1dc-15eb381c6864"] = new Pair(25, 60),
            ["36687f9e-e3a5-4dbf-b1dc-15eb381c6865"] = new Pair(25, 60),
            ["5d76a2ca-e8c0-402f-a133-2158492d58ad"] = new Pair(0, 0),     // the processor may rest
            ["94d3a615-a899-4ac5-ae2b-e4d8f634367f"] = new Pair(1, 1),     // fans before slowing down: less heat next to the battery
            ["ee12f906-d277-404b-b6da-e5fa1a576df5"] = new Pair(0, 2),     // PCIe link
            ["48e6b7a6-50f5-4782-a5d4-53bb8f07e226"] = new Pair(0, 1),     // USB selective suspend
            ["d4e98f31-5ffe-4ce1-be31-1b38b384c009"] = new Pair(1, 2),     // USB 3 link
            ["12bbebe6-58d6-4636-95bb-3217ef867c1a"] = new Pair(0, 2),     // Wi-Fi
            ["3619c3f2-afb2-4afc-b0e9-e7fef372de36"] = new Pair(2, 1),     // Intel graphics
        };

        // «OpTicX Ultra Max Performance»: on top of every value of the OpTicXit plan. Plugged in only.
        static readonly Dictionary<string, uint> UltraExtra = new Dictionary<string, uint>
        {
            ["40fbefc7-2e9d-4d25-a185-0cfd8574bac7"] = 1,   // decrease policy, second class: one step at a time
            ["984cf492-3bed-4488-a8f9-4286c97bf5ab"] = 1,   // increase time, second class
            ["d8edeb9b-95cf-4f95-a73c-b061973693c8"] = 100, // decrease time: hold the speed as long as allowed
            ["d8edeb9b-95cf-4f95-a73c-b061973693c9"] = 100,
            ["4009efa7-e72d-4cba-9edf-91084ea8cbc3"] = 1,
            ["7f2492b6-60b1-45e5-ae55-773f8cd5caec"] = 100,
            ["64fcee6b-5b1f-45a4-a76a-19b2c36ee290"] = 1,   // the same two inside a containment zone
            ["6ff13aeb-7897-4356-9999-dd9930af065f"] = 100,
            ["06cadf0e-64ed-448a-8927-ce7bf90eb35e"] = 0,   // increase threshold, second class
            ["12a0ab44-fe28-4fa9-b3bd-4b64f44960a7"] = 10,  // decrease threshold, second class
            ["c7be0679-2817-4d69-9d02-519a537ed0c6"] = 2,   // wake every core at once
            ["2ddd5a84-5a71-437e-912a-db0b8c788732"] = 1,
            ["dfd10d17-d5eb-45dd-877a-9a34ddd15c82"] = 100, // and park them as late as possible
            ["447235c7-6a8d-4cc0-8e24-9eaf70b96e2b"] = 2,   // a parked core waits at its fastest state
            ["447235c7-6a8d-4cc0-8e24-9eaf70b96e2c"] = 2,
            ["97cfac41-2217-47eb-992d-618b1977c907"] = 0,
            ["616cdaa5-695e-4545-97ad-97dc2d1bdd88"] = 100, // latency hints (input, audio): all cores, full speed
            ["616cdaa5-695e-4545-97ad-97dc2d1bdd89"] = 100,
            ["619b7505-003b-4e82-b7a6-4dd29c300971"] = 100,
            ["619b7505-003b-4e82-b7a6-4dd29c300972"] = 100,
            ["619b7505-003b-4e82-b7a6-4dd29c300973"] = 100,
            ["4b70f900-cdd9-4e66-aa26-ae8417f98173"] = 0,
            ["4b70f900-cdd9-4e66-aa26-ae8417f98174"] = 0,
            ["4b70f900-cdd9-4e66-aa26-ae8417f98175"] = 0,
            ["1facfc65-a930-4bc5-9f38-504ec097bbc0"] = 100, // a performance core starts at full speed
            ["fddc842b-8364-4edc-94cf-c17f60de1c80"] = 100,
        };

        public static IEnumerable<string> Guids => BalanceValues.Keys.Concat(UltraExtra.Keys).Distinct();

        public static PowerRecommendationPlan BuildBalance(IEnumerable<PowerSettingInfo> settings)
        {
            var plan = new PowerRecommendationPlan();
            foreach (var s in settings ?? new PowerSettingInfo[0])
            {
                if (s.SettingGuid == null || !BalanceValues.TryGetValue(s.SettingGuid.ToLowerInvariant(), out var v)) continue;
                Add(plan, s, v.Ac, false, Balance);
                Add(plan, s, v.Dc, true, Balance);
            }
            return plan;
        }

        public static PowerRecommendationPlan BuildUltra(IEnumerable<PowerSettingInfo> settings, PowerNotes notes, bool laptop, bool hot)
        {
            var list = (settings ?? new PowerSettingInfo[0]).ToList();
            var plan = PowerRecommendations.Build(list, notes, laptop);
            // A processor that already runs hot loses turbo when it can't rest, so there resting is faster.
            foreach (var t in plan.Targets.Where(t => hot && string.Equals(t.Setting.SettingGuid, IdleDisable, System.StringComparison.OrdinalIgnoreCase)).ToList())
            {
                plan.Targets.Remove(t);
                if (!plan.Changes.Remove(t)) plan.AlreadySet--;
                if (t.Setting.Ac != 0) Add(plan, t.Setting, 0, false, "hot");
                else plan.Skipped.Add(new PowerSkip { Setting = t.Setting, Reason = "hot" });
            }
            foreach (var s in list)
                if (s.SettingGuid != null && UltraExtra.TryGetValue(s.SettingGuid.ToLowerInvariant(), out var v) && plan.Targets.All(t => t.Setting != s))
                    Add(plan, s, v, false, Ultra);
            return plan;
        }

        static void Add(PowerRecommendationPlan plan, PowerSettingInfo s, uint value, bool battery, string reason)
        {
            if (!PowerRecommendations.Accepts(s, value)) { plan.Skipped.Add(new PowerSkip { Setting = s, Reason = "invalid" }); return; }
            PowerRecommendations.Add(plan, s, value, reason, battery);
        }
    }
}
