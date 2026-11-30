-- S11: concurrent assignments inside a for-generate are synthesized (one gate per copy).
library ieee;
use ieee.std_logic_1164.all;

entity s11_arch_generate is
  port (a, b : in std_logic_vector(3 downto 0); y : out std_logic_vector(3 downto 0));
end entity;

architecture rtl of s11_arch_generate is
begin
  g : for i in 0 to 3 generate
    y(i) <= a(i) xor b(i);
  end generate;
end architecture;
