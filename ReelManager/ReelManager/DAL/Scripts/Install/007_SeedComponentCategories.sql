-- ReelManager 1.0.0 — Seed Electronics Component Categories & Dynamic Attributes (007_SeedComponentCategories.sql)

INSERT INTO Categories (Slug, NameEn, NameTr, DescriptionEn, DescriptionTr, SortOrder, IsActive, CreatedAt, UpdatedAt) VALUES
('resistors', 'Resistors', 'Dirençler', 'Fixed, variable, shunt, and array resistors', 'Sabit, ayarlı, şönt ve dizi dirençler', 1, 1, SYSUTCDATETIME(), SYSUTCDATETIME()),
('capacitors', 'Capacitors', 'Kondansatörler', 'MLCC, electrolytic, tantalum, and film capacitors', 'MLCC, elektrolitik, tantal ve film kondansatörler', 2, 1, SYSUTCDATETIME(), SYSUTCDATETIME()),
('inductors', 'Inductors', 'İndüktörler', 'Power inductors, ferrite beads, and chokes', 'Güç bobinleri, ferrit boncuklar ve şok bobinleri', 3, 1, SYSUTCDATETIME(), SYSUTCDATETIME()),
('diodes', 'Diodes', 'Diyotlar', 'Rectifier, Schottky, Zener, and TVS diodes', 'Doğrultucu, Schottky, Zener ve TVS diyotlar', 4, 1, SYSUTCDATETIME(), SYSUTCDATETIME()),
('leds', 'LEDs', 'LEDler', 'Indicator, power, RGB, and IR LEDs', 'Gösterge, güç, RGB ve kızılötesi LEDler', 5, 1, SYSUTCDATETIME(), SYSUTCDATETIME()),
('transistors', 'Transistors', 'Transistörler', 'BJT, Darlington, and JFET transistors', 'BJT, Darlington ve JFET transistörler', 6, 1, SYSUTCDATETIME(), SYSUTCDATETIME()),
('mosfets', 'MOSFETs', 'MOSFETler', 'N-Channel, P-Channel, and dual power MOSFETs', 'N-Kanal, P-Kanal ve çift güç MOSFETleri', 7, 1, SYSUTCDATETIME(), SYSUTCDATETIME()),
('integrated-circuits', 'Integrated Circuits', 'Entegre Devreler', 'Op-amps, regulators, logic, interface, and memory ICs', 'Op-amp, regülatör, lojik, arayüz ve bellek entegreleri', 8, 1, SYSUTCDATETIME(), SYSUTCDATETIME()),
('microcontrollers', 'Microcontrollers', 'Mikrodenetleyiciler', 'ARM, RISC-V, AVR, PIC, and DSP MCUs', 'ARM, RISC-V, AVR, PIC ve DSP mikrodenetleyiciler', 9, 1, SYSUTCDATETIME(), SYSUTCDATETIME()),
('sensors', 'Sensors', 'Sensörler', 'Temperature, IMU, pressure, current, and optical sensors', 'Sıcaklık, IMU, basınç, akım ve optik sensörler', 10, 1, SYSUTCDATETIME(), SYSUTCDATETIME()),
('connectors', 'Connectors', 'Konnektörler', 'Headers, USB, FPC, terminal blocks, and RF connectors', 'Header, USB, FPC, klemens ve RF konnektörler', 11, 1, SYSUTCDATETIME(), SYSUTCDATETIME()),
('relays', 'Relays', 'Röleler', 'Electromechanical and solid-state relays', 'Elektromekanik ve katı hal röleleri', 12, 1, SYSUTCDATETIME(), SYSUTCDATETIME()),
('switches', 'Switches', 'Anahtarlar', 'Tactile, DIP, slide, and rotary switches', 'Tact, DIP, sürgülü ve döner anahtarlar', 13, 1, SYSUTCDATETIME(), SYSUTCDATETIME()),
('crystals', 'Crystals', 'Kristaller', 'Quartz crystals and ceramic resonators', 'Kuvars kristaller ve seramik rezonatörler', 14, 1, SYSUTCDATETIME(), SYSUTCDATETIME()),
('oscillators', 'Oscillators', 'Osilatörler', 'MEMS, TCXO, and clock oscillators', 'MEMS, TCXO ve saat osilatörleri', 15, 1, SYSUTCDATETIME(), SYSUTCDATETIME()),
('fuses', 'Fuses', 'Sigortalar', 'Resettable PTC and SMD/THT fuses', 'Kendini resetleyen PTC ve SMD/THT sigortalar', 16, 1, SYSUTCDATETIME(), SYSUTCDATETIME()),
('transformers', 'Transformers', 'Transformatörler', 'Power, pulse, and isolation transformers', 'Güç, darbe ve izolasyon transformatörleri', 17, 1, SYSUTCDATETIME(), SYSUTCDATETIME()),
('power-modules', 'Power Modules', 'Güç Modülleri', 'DC-DC converters and AC-DC power modules', 'DC-DC dönüştürücüler ve AC-DC güç modülleri', 18, 1, SYSUTCDATETIME(), SYSUTCDATETIME()),
('rf-modules', 'RF Modules', 'RF Modülleri', 'Wi-Fi, BLE, LoRa, Sub-GHz, and cellular modules', 'Wi-Fi, BLE, LoRa, Sub-GHz ve hücresel modüller', 19, 1, SYSUTCDATETIME(), SYSUTCDATETIME()),
('development-boards', 'Development Boards', 'Geliştirme Kartları', 'Evaluation kits and prototyping boards', 'Değerlendirme kitleri ve prototip kartları', 20, 1, SYSUTCDATETIME(), SYSUTCDATETIME()),
('displays', 'Displays', 'Ekranlar', 'OLED, TFT, LCD, and e-Paper displays', 'OLED, TFT, LCD ve e-Paper ekranlar', 21, 1, SYSUTCDATETIME(), SYSUTCDATETIME()),
('batteries', 'Batteries', 'Bataryalar', 'LiPo, Li-Ion, coin cell batteries and holders', 'LiPo, Li-Ion, düğme piller ve yuvaları', 22, 1, SYSUTCDATETIME(), SYSUTCDATETIME()),
('mechanical', 'Mechanical Components', 'Mekanik Parçalar', 'Standoffs, heatsinks, enclosures, and fasteners', 'Aralayıcılar, soğutucular, kutular ve bağlantı elemanları', 23, 1, SYSUTCDATETIME(), SYSUTCDATETIME()),
('pcb-materials', 'PCB Materials', 'PCB Malzemeleri', 'Solder paste, flux, stencils, and copper clad boards', 'Lehim pastası, flux, elek ve bakır plaketler', 24, 1, SYSUTCDATETIME(), SYSUTCDATETIME());

-- Dynamic category attribute definitions
INSERT INTO ComponentAttributeDefinitions (CategoryId, AttributeKey, LabelEn, LabelTr, DataType, DefaultUnit, IsFilterable, IsRequired, SortOrder)
SELECT Id, 'resistance', 'Resistance', 'Direnç Değeri', 'unit', 'Ohm', 1, 1, 1 FROM Categories WHERE Slug = 'resistors';
INSERT INTO ComponentAttributeDefinitions (CategoryId, AttributeKey, LabelEn, LabelTr, DataType, DefaultUnit, IsFilterable, IsRequired, SortOrder)
SELECT Id, 'tolerance', 'Tolerance', 'Tolerans', 'text', '%', 1, 0, 2 FROM Categories WHERE Slug = 'resistors';
INSERT INTO ComponentAttributeDefinitions (CategoryId, AttributeKey, LabelEn, LabelTr, DataType, DefaultUnit, IsFilterable, IsRequired, SortOrder)
SELECT Id, 'power_rating', 'Power Rating', 'Güç Değeri', 'unit', 'W', 1, 0, 3 FROM Categories WHERE Slug = 'resistors';

INSERT INTO ComponentAttributeDefinitions (CategoryId, AttributeKey, LabelEn, LabelTr, DataType, DefaultUnit, IsFilterable, IsRequired, SortOrder)
SELECT Id, 'capacitance', 'Capacitance', 'Kapasitans', 'unit', 'F', 1, 1, 1 FROM Categories WHERE Slug = 'capacitors';
INSERT INTO ComponentAttributeDefinitions (CategoryId, AttributeKey, LabelEn, LabelTr, DataType, DefaultUnit, IsFilterable, IsRequired, SortOrder)
SELECT Id, 'voltage_rating', 'Voltage Rating', 'Voltaj Değeri', 'unit', 'V', 1, 1, 2 FROM Categories WHERE Slug = 'capacitors';
INSERT INTO ComponentAttributeDefinitions (CategoryId, AttributeKey, LabelEn, LabelTr, DataType, DefaultUnit, IsFilterable, IsRequired, SortOrder)
SELECT Id, 'dielectric', 'Dielectric', 'Dielektrik', 'text', NULL, 1, 0, 3 FROM Categories WHERE Slug = 'capacitors';

INSERT INTO ComponentAttributeDefinitions (CategoryId, AttributeKey, LabelEn, LabelTr, DataType, DefaultUnit, IsFilterable, IsRequired, SortOrder)
SELECT Id, 'vds', 'Drain-Source Voltage (Vds)', 'Vds Voltajı', 'unit', 'V', 1, 1, 1 FROM Categories WHERE Slug = 'mosfets';
INSERT INTO ComponentAttributeDefinitions (CategoryId, AttributeKey, LabelEn, LabelTr, DataType, DefaultUnit, IsFilterable, IsRequired, SortOrder)
SELECT Id, 'rds_on', 'Rds(on)', 'Rds(on)', 'unit', 'Ohm', 1, 0, 2 FROM Categories WHERE Slug = 'mosfets';
INSERT INTO ComponentAttributeDefinitions (CategoryId, AttributeKey, LabelEn, LabelTr, DataType, DefaultUnit, IsFilterable, IsRequired, SortOrder)
SELECT Id, 'id_max', 'Continuous Drain Current (Id)', 'Maks. Akım (Id)', 'unit', 'A', 1, 0, 3 FROM Categories WHERE Slug = 'mosfets';

INSERT INTO ComponentAttributeDefinitions (CategoryId, AttributeKey, LabelEn, LabelTr, DataType, DefaultUnit, IsFilterable, IsRequired, SortOrder)
SELECT Id, 'architecture', 'Core Architecture', 'Mimari', 'text', NULL, 1, 1, 1 FROM Categories WHERE Slug = 'microcontrollers';
INSERT INTO ComponentAttributeDefinitions (CategoryId, AttributeKey, LabelEn, LabelTr, DataType, DefaultUnit, IsFilterable, IsRequired, SortOrder)
SELECT Id, 'flash_kb', 'Flash Memory', 'Flash Bellek', 'number', 'KB', 1, 0, 2 FROM Categories WHERE Slug = 'microcontrollers';
INSERT INTO ComponentAttributeDefinitions (CategoryId, AttributeKey, LabelEn, LabelTr, DataType, DefaultUnit, IsFilterable, IsRequired, SortOrder)
SELECT Id, 'ram_kb', 'SRAM', 'RAM', 'number', 'KB', 1, 0, 3 FROM Categories WHERE Slug = 'microcontrollers';
INSERT INTO ComponentAttributeDefinitions (CategoryId, AttributeKey, LabelEn, LabelTr, DataType, DefaultUnit, IsFilterable, IsRequired, SortOrder)
SELECT Id, 'clock_mhz', 'Max Clock Frequency', 'Saat Frekansı', 'unit', 'Hz', 1, 0, 4 FROM Categories WHERE Slug = 'microcontrollers';

-- Common standard SMD/THT packages
INSERT INTO Packages (Name, Footprint, MountingType, PinCount, DimensionsMm, Description, IsActive, CreatedAt, UpdatedAt) VALUES
('0402', '0402 (1005 Metric)', 'SMD', 2, '1.0 x 0.5', 'Standard 0402 chip passive package', 1, SYSUTCDATETIME(), SYSUTCDATETIME()),
('0603', '0603 (1608 Metric)', 'SMD', 2, '1.6 x 0.8', 'Standard 0603 chip passive package', 1, SYSUTCDATETIME(), SYSUTCDATETIME()),
('0805', '0805 (2012 Metric)', 'SMD', 2, '2.0 x 1.25', 'Standard 0805 chip passive package', 1, SYSUTCDATETIME(), SYSUTCDATETIME()),
('1206', '1206 (3216 Metric)', 'SMD', 2, '3.2 x 1.6', 'Standard 1206 chip passive package', 1, SYSUTCDATETIME(), SYSUTCDATETIME()),
('SOT-23', 'SOT-23-3', 'SMD', 3, '2.9 x 1.3', 'Small Outline Transistor 3-pin', 1, SYSUTCDATETIME(), SYSUTCDATETIME()),
('SOIC-8', 'SOIC-8 (3.9mm)', 'SMD', 8, '4.9 x 3.9', 'Small Outline Integrated Circuit 8-pin', 1, SYSUTCDATETIME(), SYSUTCDATETIME()),
('LQFP-48', 'LQFP-48 (7x7mm)', 'SMD', 48, '7.0 x 7.0', 'Low-profile Quad Flat Package 48-pin', 1, SYSUTCDATETIME(), SYSUTCDATETIME()),
('QFN-32', 'QFN-32 (5x5mm)', 'SMD', 32, '5.0 x 5.0', 'Quad Flat No-lead 32-pin', 1, SYSUTCDATETIME(), SYSUTCDATETIME()),
('DIP-8', 'DIP-8 (7.62mm)', 'THT', 8, '9.27 x 6.35', 'Through-Hole Dual In-line Package', 1, SYSUTCDATETIME(), SYSUTCDATETIME());

