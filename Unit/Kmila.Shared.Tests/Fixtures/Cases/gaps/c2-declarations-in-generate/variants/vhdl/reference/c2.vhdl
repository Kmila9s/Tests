-- C2: declarations inside a generate, a block inside a generate, and case-generate.
library ieee;
use ieee.std_logic_1164.all;
use ieee.numeric_std.all;

entity c2 is
  generic (MODE : natural := 1);
end entity;

architecture sim of c2 is
  type nibbles_t is array (0 to 1) of std_logic_vector(3 downto 0);
  signal a   : std_logic_vector(7 downto 0) := x"3C";
  signal y   : nibbles_t;
  signal z   : std_logic_vector(1 downto 0);
  signal sel : std_logic_vector(3 downto 0);
begin
  g : for i in 0 to 1 generate
    subtype nib_t is std_logic_vector(3 downto 0);
    constant K : natural := i + 1;
    function inc(v : nib_t) return nib_t is
    begin
      return std_logic_vector(unsigned(v) + K);
    end function;
    signal t : nib_t;
  begin
    t <= inc(a(4 * i + 3 downto 4 * i));
    b : block
      signal u : std_logic;
    begin
      u <= t(0);
      z(i) <= u;
    end block;
    y(i) <= t;
  end generate;

  c : case MODE generate
    when 0 =>
      sel <= a(3 downto 0);
    when 1 =>
      sel <= a(7 downto 4);
    when others =>
      sel <= (others => '0');
  end generate;

  process
  begin
    wait for 1 ns;
    a <= x"A5";
    wait;
  end process;
end architecture;
