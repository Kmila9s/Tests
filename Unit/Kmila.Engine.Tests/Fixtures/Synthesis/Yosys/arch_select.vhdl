-- v3.2.7 L7 (own design, MIT): one entity with two architectures. The instance that names an architecture
-- (entity work.parity16(first_bit)) gets that one, and so does the one that names xor_tree (LRM 7.3.3). No instance relies
-- on the default binding: GHDL 6's simulation takes the last architecture analysed and its synth the first.
entity parity16 is
  port (a : in bit_vector(15 downto 0); y : out bit);
end entity;
architecture first_bit of parity16 is
begin
  y <= a(0);
end architecture;
architecture xor_tree of parity16 is
begin
  y <= a(0) xor a(1) xor a(2) xor a(3) xor a(4) xor a(5) xor a(6) xor a(7)
       xor a(8) xor a(9) xor a(10) xor a(11) xor a(12) xor a(13) xor a(14) xor a(15);
end architecture;

entity arch_select is
  port (a, b : in bit_vector(15 downto 0); y_named, y_tree : out bit);
end entity;
architecture rtl of arch_select is
begin
  u_tree    : entity work.parity16(xor_tree)  port map (a => b, y => y_tree);
  u_named   : entity work.parity16(first_bit) port map (a => a, y => y_named);
end architecture;
