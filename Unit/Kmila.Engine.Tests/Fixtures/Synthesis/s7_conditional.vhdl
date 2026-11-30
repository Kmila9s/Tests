-- S7: a conditional assignment synthesizes the same way every time (no random names).
library ieee;
use ieee.std_logic_1164.all;

entity s7_conditional is
  port (a, b, s : in std_logic_vector(1 downto 0); y : out std_logic_vector(1 downto 0));
end entity;

architecture rtl of s7_conditional is
begin
  y <= a and b when s = "01" else
       a or b  when s = "10" else
       not a;
end architecture;
