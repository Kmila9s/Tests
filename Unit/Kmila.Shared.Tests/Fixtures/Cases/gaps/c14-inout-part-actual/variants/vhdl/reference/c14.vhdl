-- C14 = G104 (v3.2.5): an inout port associated with a part of a signal (renumbered indices).
library ieee;
use ieee.std_logic_1164.all;

entity drv is
  port (en : in std_logic; bus4 : inout std_logic_vector(3 downto 0); seen : out std_logic);
end entity;
architecture rtl of drv is
begin
  bus4 <= "10Z1" when en = '1' else (others => 'Z');
  seen <= bus4(0) and bus4(3);
end architecture;

library ieee;
use ieee.std_logic_1164.all;
entity c14 is
end entity;
architecture sim of c14 is
  signal data   : std_logic_vector(7 downto 0) := (others => 'Z');
  signal en1    : std_logic := '0';
  signal s1, s2 : std_logic;
begin
  u1 : entity work.drv port map (en => en1, bus4 => data(7 downto 4), seen => s1);
  u2 : entity work.drv port map (en => '1', bus4 => data(3 downto 0), seen => s2);
  process
  begin
    wait for 1 ns;
    en1 <= '1';
    wait for 1 ns;
    data(5) <= '0';
    wait;
  end process;
end architecture;
