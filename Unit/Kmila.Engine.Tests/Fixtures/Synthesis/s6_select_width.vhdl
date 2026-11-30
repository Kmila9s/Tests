-- S6: the selector of a selected assignment keeps its 3 bits.
library ieee;
use ieee.std_logic_1164.all;

entity s6_select_width is
  port (sel : in std_logic_vector(2 downto 0); a, b, c : in std_logic; y : out std_logic);
end entity;

architecture rtl of s6_select_width is
begin
  with sel select
    y <= a when "000",
         b when "101",
         c when others;
end architecture;
