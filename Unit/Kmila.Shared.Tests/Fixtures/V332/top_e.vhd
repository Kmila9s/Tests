library ieee;
use ieee.std_logic_1164.all;
entity top_e is
  port (a : in std_logic; y : out std_logic);
end entity;
architecture rtl of top_e is
  component inv is
    port (i : in std_logic; o : out std_logic);
  end component;
begin
  u0 : inv port map (i => a, o => y);
end architecture;
