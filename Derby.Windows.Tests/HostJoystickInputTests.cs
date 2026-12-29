using Derby.Input;
using Xunit;

namespace Derby.Tests
{
    public sealed class HostJoystickInputTests
    {
        [Fact]
        public void Mapper_CombinesAxesHatAndFire()
        {
            var reading = new HostJoystickReading(
                "pad",
                [true, false],
                [HostJoystickHatPosition.UpRight],
                [0.9, 0.5]);

            SpectrumJoystickState state = HostJoystickMapper.Map(reading, new HostJoystickMapping());

            Assert.Equal(
                SpectrumJoystickState.Right | SpectrumJoystickState.Up | SpectrumJoystickState.Fire,
                state);
        }

        [Fact]
        public void Mapper_AppliesDeadZoneAndCancelsOpposingDirections()
        {
            var insideDeadZone = new HostJoystickReading(
                "pad",
                [false],
                [HostJoystickHatPosition.Centered],
                [0.60, 0.40]);
            Assert.Equal(
                SpectrumJoystickState.None,
                HostJoystickMapper.Map(insideDeadZone, new HostJoystickMapping(DeadZone: 0.25)));

            var opposing = new HostJoystickReading(
                "pad",
                [false],
                [HostJoystickHatPosition.Left],
                [1.0, 0.5]);
            Assert.Equal(
                SpectrumJoystickState.None,
                HostJoystickMapper.Map(opposing, new HostJoystickMapping()));
        }

        [Fact]
        public void Mapper_IgnoresDisabledOrUnavailableControls()
        {
            var reading = new HostJoystickReading("pad", [true], [], []);
            var mapping = new HostJoystickMapping(12, 13, -1, -1, 0.25);

            Assert.Equal(SpectrumJoystickState.None, HostJoystickMapper.Map(reading, mapping));
        }

        [Fact]
        public void InputController_UsesPreferredDeviceAndClearsWhenUnavailableOrDisabled()
        {
            var source = new FakeJoystickSource
            {
                Reading = new HostJoystickReading("second", [true], [], [0.5, 0.5])
            };
            var controller = new HostJoystickInputController(source);

            Assert.Equal(
                SpectrumJoystickState.Fire,
                controller.Poll(new HostJoystickChannelSettings(PreferredDeviceId: "second")));
            Assert.Equal("second", source.LastPreferredDeviceId);

            source.Available = false;
            Assert.Equal(SpectrumJoystickState.None, controller.Poll(new HostJoystickChannelSettings()));

            source.Available = true;
            Assert.Equal(SpectrumJoystickState.None, controller.Poll(new HostJoystickChannelSettings(Enabled: false)));
            Assert.Equal(2, source.ReadCount);
        }

        [Fact]
        public void InputController_PollsTwoDevicesIndependently()
        {
            var source = new MultiJoystickSource(
                new HostJoystickReading("pad-1", [true], [], [0.5, 0.5]),
                new HostJoystickReading("pad-2", [false], [], [0.0, 0.5]));
            var controller = new HostJoystickInputController(source);

            SpectrumJoystickState first = controller.Poll(
                new HostJoystickChannelSettings(PreferredDeviceId: "pad-1"),
                "pad-1");
            SpectrumJoystickState second = controller.Poll(
                new HostJoystickChannelSettings(PreferredDeviceId: "pad-2"),
                "pad-2");

            Assert.Equal(SpectrumJoystickState.Fire, first);
            Assert.Equal(SpectrumJoystickState.Left, second);
            Assert.Equal(["pad-1", "pad-2"], source.RequestedDeviceIds);
        }

        [Fact]
        public void DeviceProfileId_SurvivesUsbPortAndRuntimeIdChanges()
        {
            var firstPort = new HostJoystickDevice(
                "runtime-port-a",
                "HID-compliant game controller",
                4,
                12,
                1,
                HardwareVendorId: 0x1234,
                HardwareProductId: 0x5678);
            var secondPort = firstPort with { Id = "runtime-port-b" };

            Assert.Equal(firstPort.ProfileId, secondPort.ProfileId);
            Assert.Equal("1234:5678:4:12:1", firstPort.ProfileId);
        }

        [Fact]
        public void DisplayLabels_IdentifyDuplicateGenericControllers()
        {
            HostJoystickDevice[] devices =
            [
                new("second", "HID-compliant game controller", 2, 8, 1,
                    HardwareVendorId: 0x0810, HardwareProductId: 0xE501),
                new("first", "HID-compliant game controller", 2, 8, 1,
                    HardwareVendorId: 0x0810, HardwareProductId: 0xE501)
            ];

            IReadOnlyDictionary<string, string> labels =
                HostJoystickDeviceIdentity.CreateDisplayLabels(devices);

            Assert.Equal("Game controller [0810:E501] #1", labels["first"]);
            Assert.Equal("Game controller [0810:E501] #2", labels["second"]);
            Assert.Contains("VID 0810 / PID E501", HostJoystickDeviceIdentity.DescribeHardware(devices[0]));
        }

        [Fact]
        public void DisplayLabels_UseKnownProductNamesForGenericWindowsLabels()
        {
            HostJoystickDevice[] devices =
            [
                new("dualshock", "HID-compliant game controller", 6, 14, 1,
                    HardwareVendorId: 0x054C, HardwareProductId: 0x09CC),
                new("speedlink", "HID-compliant game controller", 2, 4, 0,
                    HardwareVendorId: 0x0738, HardwareProductId: 0x2217)
            ];

            IReadOnlyDictionary<string, string> labels =
                HostJoystickDeviceIdentity.CreateDisplayLabels(devices);

            Assert.Equal("Sony DualShock 4", labels["dualshock"]);
            Assert.Equal("Speedlink Competition Pro", labels["speedlink"]);
        }

        [Fact]
        public void Identification_UsesDeviceBaselineInsteadOfAssumedAxisCentre()
        {
            var baseline = new HostJoystickReading(
                "dualshock",
                [false, false],
                [HostJoystickHatPosition.Centered],
                [0.5, 0.5, 0.0, 0.0]);

            Assert.False(HostJoystickIdentification.HasMeaningfulChange(baseline, baseline));
            Assert.False(HostJoystickIdentification.HasMeaningfulChange(
                baseline,
                new HostJoystickReading(
                    "dualshock",
                    [false, false],
                    [HostJoystickHatPosition.Centered],
                    [0.51, 0.49, 0.0, 0.0])));
        }

        [Fact]
        public void Identification_DetectsButtonHatAndAxisChanges()
        {
            var baseline = new HostJoystickReading(
                "pad",
                [false],
                [HostJoystickHatPosition.Centered],
                [0.5]);

            Assert.True(HostJoystickIdentification.HasMeaningfulChange(
                baseline,
                new HostJoystickReading("pad", [true], [HostJoystickHatPosition.Centered], [0.5])));
            Assert.True(HostJoystickIdentification.HasMeaningfulChange(
                baseline,
                new HostJoystickReading("pad", [false], [HostJoystickHatPosition.Left], [0.5])));
            Assert.True(HostJoystickIdentification.HasMeaningfulChange(
                baseline,
                new HostJoystickReading("pad", [false], [HostJoystickHatPosition.Centered], [0.75])));
        }

        [Fact]
        public void Resolver_ReconnectsExplicitDeviceByPortableProfile()
        {
            var reconnected = new HostJoystickDevice(
                "new-port-id",
                "Controller",
                2,
                8,
                1,
                HardwareVendorId: 0x1111,
                HardwareProductId: 0x2222);
            var channel = new HostJoystickChannelSettings(
                PreferredDeviceId: "old-port-id",
                PreferredDeviceProfileId: reconnected.ProfileId);

            HostJoystickDevice? resolved = HostJoystickDeviceResolver.Resolve(
                channel,
                [reconnected],
                new HashSet<string>());

            Assert.Same(reconnected, resolved);
        }

        [Fact]
        public void Resolver_AutomaticKeepsPreviousThenClaimsNextDevice()
        {
            var first = new HostJoystickDevice("first", "Pad A", 2, 8, 1);
            var second = new HostJoystickDevice("second", "Pad B", 2, 8, 1);
            var claimed = new HashSet<string>(StringComparer.Ordinal);

            HostJoystickDevice? controller1 = HostJoystickDeviceResolver.Resolve(
                new HostJoystickChannelSettings(),
                [second, first],
                claimed,
                previousAutomaticDeviceId: "first");
            claimed.Add(controller1!.Id);
            HostJoystickDevice? controller2 = HostJoystickDeviceResolver.Resolve(
                new HostJoystickChannelSettings(),
                [second, first],
                claimed);

            Assert.Same(first, controller1);
            Assert.Same(second, controller2);
        }

        [Fact]
        public void SettingsStore_RoundTripsAndRecoversFromInvalidJson()
        {
            string folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            string path = Path.Combine(folder, "joystick.json");
            try
            {
                var store = new JoystickSettingsStore(path);
                var expected = new HostJoystickSettings(
                    Enabled: true,
                    PreferredDeviceId: "controller-2",
                    Mapping: new HostJoystickMapping(3, 4, -1, 7, 0.35),
                    Interface: SpectrumJoystickInterface.SinclairKeys6To0,
                    Controller2: new HostJoystickChannelSettings(
                        Enabled: true,
                        PreferredDeviceId: "controller-3",
                        Interface: SpectrumJoystickInterface.SinclairKeys1To5));

                store.Save(expected);
                Assert.Equal(expected, store.Load());

                File.WriteAllText(path, "not json");
                Assert.Equal(new HostJoystickSettings(), store.Load());
            }
            finally
            {
                if (Directory.Exists(folder))
                    Directory.Delete(folder, true);
            }
        }

        [Fact]
        public void SettingsStore_RoundTripsDeviceProfiles()
        {
            string folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            string path = Path.Combine(folder, "joystick.json");
            try
            {
                const string profileId = "1234:5678:2:8:1";
                var settings = new HostJoystickSettings(
                    PreferredDeviceId: "port-a",
                    PreferredDeviceProfileId: profileId,
                    DeviceProfiles: new Dictionary<string, HostJoystickDeviceProfile>
                    {
                        [profileId] = new(profileId, new HostJoystickMapping(1, 0, -1, 3, 0.4))
                    });

                var store = new JoystickSettingsStore(path);
                store.Save(settings);
                HostJoystickSettings loaded = store.Load();

                Assert.Equal(profileId, loaded.PreferredDeviceProfileId);
                HostJoystickDeviceProfile profile = Assert.Single(loaded.DeviceProfiles!).Value;
                Assert.Equal(new HostJoystickMapping(1, 0, -1, 3, 0.4), profile.EffectiveMapping);
            }
            finally
            {
                if (Directory.Exists(folder))
                    Directory.Delete(folder, true);
            }
        }

        [Fact]
        public void ConfigurationForm_FullerOnEitherChannelRoundTripsAndDrivesThePort()
        {
            Exception? failure = null;
            var thread = new Thread(() =>
            {
                string folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
                try
                {
                    Directory.CreateDirectory(folder);
                    var store = new JoystickSettingsStore(Path.Combine(folder, "joystick.json"));
                    HostJoystickDevice[] devices = [new("pad1", "Controller A", 2, 4, 1), new("pad2", "Controller B", 2, 4, 1)];
                    var settings = new HostJoystickSettings();
                    Assert.False(settings.Controller2Settings.Enabled);
                    var reading = new HostJoystickReading("pad1", [true, false, false, false],
                        [HostJoystickHatPosition.UpRight], [0.9, 0.1]);
                    using var form = new JoystickConfigurationForm(settings.Controller1Settings,
                        settings.Controller2Settings with { Enabled = true }, devices, new MultiJoystickSource(reading));
                    var selectors = Descendants(form).OfType<System.Windows.Forms.ComboBox>()
                        .Where(box => box.FindStringExact("Fuller") >= 0)
                        .OrderBy(box => box.PointToScreen(System.Drawing.Point.Empty).X).ToArray();
                    Assert.Equal(2, selectors.Length);
                    Assert.Equal("Kempston", selectors[0].Text);
                    Assert.StartsWith("Sinclair 2", selectors[1].Text);
                    selectors[0].SelectedIndex = selectors[0].FindStringExact("Fuller");
                    Assert.Equal(SpectrumJoystickInterface.Fuller, form.Controller1Settings.EffectiveInterface);
                    store.Save(settings.WithController1(form.Controller1Settings) with { Controller2 = form.Controller2Settings });
                    var saved = store.Load();
                    using var reopened = new JoystickConfigurationForm(saved.Controller1Settings, saved.Controller2Settings, devices);
                    var channel = reopened.Controller1Settings;
                    Assert.Equal(SpectrumJoystickInterface.Fuller, channel.EffectiveInterface);
                    Assert.Equal(SpectrumJoystickInterface.SinclairKeys6To0, reopened.Controller2Settings.EffectiveInterface);
                    var machine = new SpectrumMachine(Path.Combine(AppContext.BaseDirectory, "ROMs"));
                    machine.SetJoystickState(channel.EffectiveInterface, HostJoystickMapper.Map(reading, channel.EffectiveMapping));
                    Assert.Equal(0x76, machine.DebugReadPort(0x007F));
                    Assert.Equal(0, machine.DebugReadPort(0x001F));
                    selectors[0].SelectedIndex = 0;
                    selectors[1].SelectedIndex = selectors[1].FindStringExact("Fuller");
                    Assert.Equal(SpectrumJoystickInterface.Fuller, form.Controller2Settings.EffectiveInterface);
                }
                catch (Exception error)
                {
                    failure = error;
                }
                finally
                {
                    if (Directory.Exists(folder))
                        Directory.Delete(folder, true);
                }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            Assert.True(thread.Join(TimeSpan.FromSeconds(15)));
            if (failure != null)
                throw new Xunit.Sdk.XunitException(failure.ToString());
        }

        [Fact]
        public void SettingsWrittenBeforeInterfaceSelection_DefaultToKempston()
        {
            string folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            string path = Path.Combine(folder, "joystick.json");
            try
            {
                Directory.CreateDirectory(folder);
                File.WriteAllText(path, "{\"Enabled\":true,\"PreferredDeviceId\":null}");

                HostJoystickSettings settings = new JoystickSettingsStore(path).Load();

                Assert.Null(settings.Interface);
                Assert.Equal(SpectrumJoystickInterface.Kempston, settings.EffectiveInterface);
                Assert.True(settings.Controller1Settings.Enabled);
                Assert.False(settings.Controller2Settings.Enabled);
            }
            finally
            {
                if (Directory.Exists(folder))
                    Directory.Delete(folder, true);
            }
        }

        [Fact]
        public void SettingsStore_MigratesLegacyProductPath()
        {
            string folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            string current = Path.Combine(folder, "Derby", "joystick.json");
            string legacy = Path.Combine(folder, "Legacy", "joystick.json");
            try
            {
                var expected = new HostJoystickSettings(Enabled: true, PreferredDeviceId: "pad-1");
                new JoystickSettingsStore(legacy).Save(expected);

                HostJoystickSettings loaded = new JoystickSettingsStore(current, legacy).Load();

                Assert.Equal(expected, loaded);
                Assert.True(File.Exists(current));
            }
            finally
            {
                if (Directory.Exists(folder))
                    Directory.Delete(folder, true);
            }
        }

        [Fact]
        public void ConfigurationForm_RetainsTheDisplayedMapping()
        {
            Exception? failure = null;
            var thread = new Thread(() =>
            {
                try
                {
                    var expected = new HostJoystickMapping(1, 2, 1, 3, 0.35);
                    var device = new HostJoystickDevice(
                        "stable-pad-id",
                        "Test Controller",
                        4,
                        6,
                        2,
                        LegacyId: "legacy-pad-id");
                    using var form = new JoystickConfigurationForm(
                        new HostJoystickChannelSettings(
                            PreferredDeviceId: "legacy-pad-id",
                            Mapping: expected,
                            Interface: SpectrumJoystickInterface.SinclairKeys1To5),
                        new HostJoystickChannelSettings(
                            Enabled: false,
                            Interface: SpectrumJoystickInterface.SinclairKeys6To0),
                        [device]);

                    Assert.Equal(expected, form.Controller1Settings.EffectiveMapping);
                    Assert.Equal(SpectrumJoystickInterface.SinclairKeys1To5, form.Controller1Settings.EffectiveInterface);
                    Assert.Equal("stable-pad-id", form.Controller1Settings.PreferredDeviceId);
                    Assert.False(form.Controller2Settings.Enabled);
                }
                catch (Exception exception)
                {
                    failure = exception;
                }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            Assert.True(thread.Join(TimeSpan.FromSeconds(10)), "The joystick configuration test timed out.");
            if (failure != null)
                throw new Xunit.Sdk.XunitException(failure.ToString());
        }

        [Fact]
        public void ConfigurationForm_LoadsMappingFromDeviceProfile()
        {
            Exception? failure = null;
            var thread = new Thread(() =>
            {
                try
                {
                    var expected = new HostJoystickMapping(2, 3, -1, 5, 0.45);
                    var device = new HostJoystickDevice(
                        "new-port-id",
                        "HID-compliant game controller",
                        4,
                        8,
                        1,
                        HardwareVendorId: 0x1234,
                        HardwareProductId: 0x5678);
                    var profiles = new Dictionary<string, HostJoystickDeviceProfile>
                    {
                        [device.ProfileId] = new(device.ProfileId, expected)
                    };
                    using var form = new JoystickConfigurationForm(
                        new HostJoystickChannelSettings(
                            PreferredDeviceId: "old-port-id",
                            PreferredDeviceProfileId: device.ProfileId),
                        new HostJoystickChannelSettings(Enabled: false),
                        [device],
                        deviceProfiles: profiles);

                    Assert.Equal("new-port-id", form.Controller1Settings.PreferredDeviceId);
                    Assert.Equal(device.ProfileId, form.Controller1Settings.PreferredDeviceProfileId);
                    Assert.Equal(expected, form.Controller1Settings.EffectiveMapping);
                    Assert.Equal(expected, form.DeviceProfiles[device.ProfileId].EffectiveMapping);
                }
                catch (Exception exception)
                {
                    failure = exception;
                }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            Assert.True(thread.Join(TimeSpan.FromSeconds(10)), "The joystick configuration test timed out.");
            if (failure != null)
                throw new Xunit.Sdk.XunitException(failure.ToString());
        }

        [Theory]
        [InlineData(SpectrumJoystickInterface.SinclairKeys1To5, "Sinclair 1 (keys 1-5; Interface II socket 2)")]
        [InlineData(SpectrumJoystickInterface.SinclairKeys6To0, "Sinclair 2 (keys 6-0; Interface II socket 1)")]
        public void ConfigurationForm_UsesGameFacingSinclairNames(
            SpectrumJoystickInterface joystickInterface,
            string expectedLabel)
        {
            Exception? failure = null;
            var thread = new Thread(() =>
            {
                try
                {
                    using var form = new JoystickConfigurationForm(
                        new HostJoystickChannelSettings(Interface: joystickInterface),
                        new HostJoystickChannelSettings(Enabled: false),
                        []);
                    string[] labels = Descendants(form)
                        .OfType<System.Windows.Forms.ComboBox>()
                        .SelectMany(selector => selector.Items.Cast<object>())
                        .Select(item => item.ToString() ?? string.Empty)
                        .ToArray();

                    Assert.Contains(expectedLabel, labels);
                    Assert.Equal(joystickInterface, form.Controller1Settings.EffectiveInterface);
                }
                catch (Exception exception)
                {
                    failure = exception;
                }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            Assert.True(thread.Join(TimeSpan.FromSeconds(10)), "The joystick configuration test timed out.");
            if (failure != null)
                throw new Xunit.Sdk.XunitException(failure.ToString());
        }

        private static IEnumerable<System.Windows.Forms.Control> Descendants(System.Windows.Forms.Control root)
        {
            foreach (System.Windows.Forms.Control child in root.Controls)
            {
                yield return child;
                foreach (System.Windows.Forms.Control descendant in Descendants(child))
                    yield return descendant;
            }
        }

        private sealed class FakeJoystickSource : IHostJoystickSource
        {
            public bool Available { get; set; } = true;
            public HostJoystickReading Reading { get; set; } = new("pad", [], [], []);
            public string? LastPreferredDeviceId { get; private set; }
            public int ReadCount { get; private set; }

            public IReadOnlyList<HostJoystickDevice> GetDevices() =>
                [new HostJoystickDevice(Reading.DeviceId, "Test Controller", Reading.Axes.Count, Reading.Buttons.Count, Reading.Switches.Count)];

            public bool TryRead(string? preferredDeviceId, out HostJoystickReading reading)
            {
                ReadCount++;
                LastPreferredDeviceId = preferredDeviceId;
                reading = Reading;
                return Available && (preferredDeviceId == null || preferredDeviceId == Reading.DeviceId);
            }

            public void Dispose()
            {
            }
        }

        private sealed class MultiJoystickSource(params HostJoystickReading[] readings) : IHostJoystickSource
        {
            private readonly Dictionary<string, HostJoystickReading> readingsById =
                readings.ToDictionary(reading => reading.DeviceId, StringComparer.Ordinal);

            public List<string?> RequestedDeviceIds { get; } = new();

            public IReadOnlyList<HostJoystickDevice> GetDevices() => readingsById.Values
                .Select(reading => new HostJoystickDevice(
                    reading.DeviceId,
                    reading.DeviceId,
                    reading.Axes.Count,
                    reading.Buttons.Count,
                    reading.Switches.Count))
                .ToArray();

            public bool TryRead(string? preferredDeviceId, out HostJoystickReading reading)
            {
                RequestedDeviceIds.Add(preferredDeviceId);
                if (preferredDeviceId != null && readingsById.TryGetValue(preferredDeviceId, out HostJoystickReading? found))
                {
                    reading = found;
                    return true;
                }

                reading = null!;
                return false;
            }

            public void Dispose()
            {
            }
        }
    }
}
